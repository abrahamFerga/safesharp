using System.Collections.Immutable;
using SafeSharp.Analysis;
using SafeSharp.IR;

namespace SafeSharp.UnitTests;

/// <summary>
/// Property test of ownership and borrow analysis on random control flow graphs, including irreducible ones that no C#
/// source produces. The expected results come from visiting every reachable combination of block, live owners and bound
/// references, which is exact but exponential in the number of locals. Accepted programs then run on a model heap along
/// random paths.
/// </summary>
public class RandomMirTests
{
    private const int OwnerCount = 3;
    private const int FirstOwner = 2;
    private const int Integer = FirstOwner + OwnerCount;
    private const int FirstReference = Integer + 1;
    private static readonly MirOperand Condition = new MirOperand.Copy(new Place(new LocalId(1)));
    private static readonly MirRvalue One = new MirRvalue.Use(MirOperand.ConstInt32(1));

    private static readonly MirType Box = MirType.Owner(new ClassId(0));
    private static readonly MirType Pair = MirType.Owner(new ClassId(1));
    private static readonly ImmutableArray<MirClass> Classes =
    [
        new(new ClassId(0), "Box", [new MirField("Value", MirType.Int32), new MirField("Other", MirType.Int32)]),
        new(new ClassId(1), "Pair", [new MirField("Number", MirType.Int32), new MirField("First", Box), new MirField("Second", Box)]),
    ];

    public enum Shape
    {
        /// <summary>The three owners own objects with two fields.</summary>
        Objects,
        Arrays,

        /// <summary>The three owners own objects that own two more.</summary>
        Nested,
    }

    [Theory]
    [InlineData(Shape.Objects, 0, 500)]
    [InlineData(Shape.Arrays, 0, 500)]
    [InlineData(Shape.Nested, 0, 500)]
    [InlineData(Shape.Objects, 2, 100)]
    [InlineData(Shape.Arrays, 2, 100)]
    [InlineData(Shape.Nested, 2, 100)]
    [InlineData(Shape.Nested, 3, 50)]
    public void Analysis_is_exact_and_accepted_programs_are_memory_safe(Shape shape, int referenceCount, int minimumAccepted)
    {
        int accepted = 0;
        for (int seed = 0; seed < 4_000; seed++)
        {
            var random = new Random(seed);
            var program = new Generator(random, shape, referenceCount).Generate();
            Assert.Empty(MirVerifier.CheckLowered(program));

            var result = OwnershipAnalysis.Run(program);
            var diagnostics = result.Diagnostics.AddRange(BorrowAnalysis.Run(program));

            var expected = Expectation.Of(program.Methods[0]);
            string[] actual = [.. diagnostics.Select(d => $"{d.Code} at {d.Span!.StartLine}").Distinct().Order(StringComparer.Ordinal)];
            Assert.True(
                expected.Diagnostics.SequenceEqual(actual),
                $"seed {seed}: expected [{string.Join(", ", expected.Diagnostics)}], actual [{string.Join(", ", actual)}]\n{MirPrinter.Print(program)}");
            if (!diagnostics.IsEmpty)
            {
                // The verifier must find every wrong loan on its own.
                Assert.False(
                    result.Program is { } invalid && MirVerifier.TryVerify(invalid, out _, out _),
                    $"seed {seed}: the verifier accepts\n{MirPrinter.Print(program)}");
            }
            else
            {
                // Lexical scopes always give every block one set of bound references, but these graphs may not.
                var elaborated = result.Program!;
                bool isValid = MirVerifier.TryVerify(elaborated, out _, out var errors);
                Assert.True(isValid == expected.IsExact, $"seed {seed}: {string.Join('\n', errors)}\n{MirPrinter.Print(elaborated)}");
                accepted += isValid ? 1 : 0;
                for (int mutation = 0; isValid && mutation < 4; mutation++)
                {
                    CheckMutant(elaborated, random, seed);
                }

                for (int walk = 0; isValid && walk < 20; walk++)
                {
                    new ModelMachine(elaborated.Methods[0]).Run(random);
                }
            }
        }

        // Guards against a generator that only explores one side.
        Assert.InRange(accepted, minimumAccepted, 3_600);
    }

    /// <summary>
    /// Damages a correct program. If the verifier still accepts it, the damage must be harmless: it must not depend on the
    /// analyses to be right.
    /// </summary>
    private static void CheckMutant(MirProgram program, Random random, int seed)
    {
        var main = program.Methods[0];
        int block = random.Next(main.Blocks.Length);
        var statements = main.Blocks[block].Statements;
        var others = main.Blocks[random.Next(main.Blocks.Length)].Statements;
        if (statements.IsEmpty || others.IsEmpty)
        {
            return;
        }

        int position = random.Next(statements.Length);
        var changed = random.Next(5) switch
        {
            0 => statements.RemoveAt(position),
            1 => statements.Insert(random.Next(statements.Length + 1), statements[position]),
            2 => statements.RemoveAt(position).Insert(random.Next(statements.Length), statements[position]),
            3 => statements.Insert(position, others[random.Next(others.Length)]),
            _ => statements.Insert(position, new MirStatement.Drop(new LocalId(FirstOwner + random.Next(OwnerCount)))),
        };
        var mutant = program with
        {
            Methods = program.Methods.SetItem(0, main with { Blocks = main.Blocks.SetItem(block, main.Blocks[block] with { Statements = changed }) }),
        };
        if (!MirVerifier.TryVerify(mutant, out _, out _))
        {
            return;
        }

        for (int walk = 0; walk < 20; walk++)
        {
            try
            {
                new ModelMachine(mutant.Methods[0]).Run(random);
            }
            catch (Xunit.Sdk.XunitException e)
            {
                Assert.Fail($"seed {seed}: the verifier accepts a program where {e.Message}\n{MirPrinter.Print(mutant)}");
            }
        }
    }

    private static bool IsReference(LocalId local, MirMethod method) => method.Locals[local.Index].Type.IsReference;

    /// <summary>
    /// <c>int Main()</c> with a bool, an int, three owners and some references. All but the references are initialized at
    /// the start, as C# definite assignment guarantees for everything that is used.
    /// </summary>
    private sealed class Generator(Random random, Shape shape, int referenceCount)
    {
        private static readonly Place N = new(new LocalId(Integer));
        private readonly MirType _owned = shape switch { Shape.Objects => Box, Shape.Arrays => MirType.Int32Array, _ => Pair };
        private readonly List<MirLocal> _locals = [];
        private readonly List<MirStatement> _statements = [];
        private int _line;

        public MirProgram Generate()
        {
            AddLocal(MirType.Int32, MirLocalKind.Return, null);
            AddLocal(MirType.Bool, MirLocalKind.User, "c");
            for (int i = 0; i < OwnerCount; i++)
            {
                AddLocal(_owned, MirLocalKind.User, $"o{i}");
            }

            AddLocal(MirType.Int32, MirLocalKind.User, "n");
            int blockCount = random.Next(1, 9);
            var bodies = new List<MirStatement[]>[blockCount];
            for (int i = 0; i < blockCount; i++)
            {
                bodies[i] = [];
                for (int n = random.Next(3); n > 0; n--)
                {
                    bodies[i].Add(RandomStatement());
                }
            }

            for (int i = 0; i < referenceCount; i++)
            {
                InsertReference(bodies, i);
            }

            Assign(new Place(LocalId.Return), One);
            Assign(new Place(new LocalId(1)), new MirRvalue.Use(new MirOperand.ConstBool(true)));
            Assign(N, One);
            for (int i = 0; i < OwnerCount; i++)
            {
                AssignNew(new Place(new LocalId(FirstOwner + i)), _owned);
            }

            bodies[0].Insert(0, TakeStatements());
            var takes = new MirType[] { _owned };
            MirType[] uses = referenceCount > 0 ? [_locals[FirstReference].Type, _owned] : takes;
            var blocks = new MirBlock[blockCount];
            for (int i = 0; i < blockCount; i++)
            {
                // No block may jump to the entry block: it would initialize the owners again.
                var terminator = RandomTerminator(blockCount);
                IEnumerable<MirStatement> scopeEnds = terminator is MirTerminator.Return
                    ? Enumerable.Range(FirstOwner, OwnerCount).Select(o => new MirStatement.StorageDead(new LocalId(o)))
                    : [];
                blocks[i] = new MirBlock([.. bodies[i].SelectMany(s => s), .. scopeEnds], terminator);
            }

            return new MirProgram(
                Classes,
                [
                    new MirMethod(new MethodId(0), "Program.Main()", MirType.Int32, ParameterCount: 0, [.. _locals], KeepReachable(blocks)),
                    Callee(1, "Program.Take(owner)", MirType.Void, takes),
                    Callee(2, "Program.Use(reference,owner)", MirType.Int32, uses),
                ],
                new MethodId(0));
        }

        private LocalId AddLocal(MirType type, MirLocalKind kind, string? name)
        {
            var id = new LocalId(_locals.Count);
            _locals.Add(new MirLocal(id, type, kind, name));
            return id;
        }

        private SourceSpan NextSpan() => new("random", ++_line, 1, _line, 2);

        private void Assign(Place destination, MirRvalue value) => _statements.Add(new MirStatement.Assign(destination, value, NextSpan()));

        private void Read(Place source) => Assign(new Place(LocalId.Return), new MirRvalue.Use(new MirOperand.Copy(source)));

        private MirStatement[] TakeStatements()
        {
            MirStatement[] statements = [.. _statements];
            _statements.Clear();
            return statements;
        }

        private LocalId AnyOwner() => new(FirstOwner + random.Next(OwnerCount));

        /// <summary>Stores a new object or array in a place, with temporaries for the objects that it owns.</summary>
        private void AssignNew(Place destination, MirType type)
        {
            MirRvalue value = type.Kind == MirTypeKind.Array
                ? new MirRvalue.AllocateArray(MirType.Int32, new MirOperand.Copy(N))
                : new MirRvalue.Construct(type.Class, [.. Classes[type.Class.Index].Fields.Select(f =>
                    f.Type.IsOwner ? new MirOperand.Move(NewTemporary(f.Type)) : MirOperand.ConstInt32(1)).ToArray()]);
            Assign(destination, value);
        }

        private LocalId NewTemporary(MirType type)
        {
            var temporary = AddLocal(type, MirLocalKind.Temporary, null);
            AssignNew(new Place(temporary), type);
            return temporary;
        }

        /// <summary>A place and the steps of its type, down to a random depth.</summary>
        private (Place Place, MirType Type) AnyPart(Place place, MirType type)
        {
            while (type.IsOwner && random.Next(4) > 0)
            {
                if (type.Kind == MirTypeKind.Array)
                {
                    (place, type) = (place.Element(N.Root), MirType.Int32);
                }
                else
                {
                    var fields = Classes[type.Class.Index].Fields;
                    int field = random.Next(fields.Length);
                    (place, type) = (place.Field(new FieldId(field)), fields[field].Type);
                }
            }

            return (place, type);
        }

        private void Access(Place place, MirType type, bool canWrite)
        {
            bool isWrite = canWrite && random.Next(2) == 0;
            if (type == MirType.Int32)
            {
                if (isWrite)
                {
                    Assign(place, One);
                }
                else if (place.Indexes.Any() && random.Next(3) == 0)
                {
                    _statements.Add(new MirStatement.CheckIndex(place, NextSpan()));
                }
                else
                {
                    Read(place);
                }
            }
            else if (isWrite && place.IsLocal)
            {
                AssignNew(place, type);
            }
            else if (isWrite)
            {
                var value = NewTemporary(type);
                _statements.Add(new MirStatement.Replace(place, new MirOperand.Move(value), NextSpan()));
            }
            else if (type.Kind == MirTypeKind.Array)
            {
                Assign(new Place(LocalId.Return), new MirRvalue.LengthOf(place));
            }
            else
            {
                Read(place.Field(new FieldId(0)));
            }
        }

        private MirStatement[] RandomStatement()
        {
            switch (random.Next(referenceCount > 0 ? 5 : 4))
            {
                case 0:
                    Assign(new Place(AnyOwner()), new MirRvalue.Use(new MirOperand.Move(AnyOwner())));
                    break;
                case 4:
                    Access(N, MirType.Int32, canWrite: true);
                    break;
                default:
                    var (place, type) = AnyPart(new Place(AnyOwner()), _owned);
                    Access(place, type, canWrite: true);
                    break;
            }

            return TakeStatements();
        }

        /// <summary>Inserts a borrow, a use and an end of one reference, usually in this order.</summary>
        private void InsertReference(List<MirStatement[]>[] bodies, int number)
        {
            var parent = number > 0 && random.Next(3) == 0 ? _locals[FirstReference + random.Next(number)] : null;
            var (place, type) = parent is not null ? AnyPart(new Place(parent.Id).Referent(), parent.Type.Referent)
                : random.Next(4) == 0 ? (N, MirType.Int32)
                : AnyPart(new Place(AnyOwner()), _owned);
            bool isExclusive = parent?.Type.Kind != MirTypeKind.SharedReference && random.Next(2) == 0;

            // References come directly after the int, before all temporaries.
            var reference = new LocalId(FirstReference + number);
            InsertLocal(new MirLocal(reference, MirType.Reference(type, isExclusive), MirLocalKind.User, $"r{number}"), bodies);
            Assign(new Place(reference), new MirRvalue.Borrow(place, isExclusive));
            var borrow = TakeStatements();
            var (used, usedType) = AnyPart(new Place(reference).Referent(), type);
            Access(used, usedType, isExclusive);
            var use = TakeStatements();
            MirStatement[] end = [new MirStatement.StorageDead(reference)];

            var home = bodies[random.Next(bodies.Length)];
            int start = random.Next(home.Count + 1);
            home.Insert(start, borrow);
            int middle = random.Next(start + 1, home.Count + 1);
            home.Insert(middle, use);
            if (random.Next(4) > 0)
            {
                home.Insert(random.Next(middle + 1, home.Count + 1), end);
            }
            else
            {
                var other = bodies[random.Next(bodies.Length)];
                other.Insert(random.Next(other.Count + 1), end);
            }
        }

        /// <summary>Adds a local in the middle and renumbers the ones after it, which are all temporaries.</summary>
        private void InsertLocal(MirLocal local, List<MirStatement[]>[] bodies)
        {
            int position = local.Id.Index;
            LocalId Shift(LocalId id) => id.Index >= position ? new LocalId(id.Index + 1) : id;
            MirOperand ShiftOperand(MirOperand operand) => operand is MirOperand.Move move ? new MirOperand.Move(Shift(move.Source)) : operand;
            MirStatement ShiftStatement(MirStatement statement) => statement switch
            {
                MirStatement.Assign assign => assign with
                {
                    Destination = new Place(Shift(assign.Destination.Root), assign.Destination.Path),
                    Value = assign.Value switch
                    {
                        MirRvalue.Use use => new MirRvalue.Use(ShiftOperand(use.Operand)),
                        MirRvalue.Construct construct => construct with { Fields = [.. construct.Fields.Select(ShiftOperand)] },
                        var value => value,
                    },
                },
                MirStatement.Replace replace => replace with { Value = ShiftOperand(replace.Value) },
                _ => statement,
            };

            _locals.Insert(position, local);
            for (int i = position + 1; i < _locals.Count; i++)
            {
                _locals[i] = _locals[i] with { Id = new LocalId(i) };
            }

            foreach (var body in bodies)
            {
                for (int i = 0; i < body.Count; i++)
                {
                    body[i] = [.. body[i].Select(ShiftStatement)];
                }
            }
        }

        private MirTerminator RandomTerminator(int blockCount)
        {
            BlockId AnyBlock() => new(random.Next(1, blockCount));
            return blockCount == 1 ? new MirTerminator.Return() : random.Next(referenceCount > 0 ? 7 : 6) switch
            {
                0 => new MirTerminator.Goto(AnyBlock()),
                1 or 2 => new MirTerminator.CondBranch(Condition, AnyBlock(), AnyBlock()),
                3 or 4 => new MirTerminator.Call(new MethodId(1), [new MirOperand.Move(AnyOwner())], null, AnyBlock(), NextSpan()),
                5 => new MirTerminator.Return(),
                _ => new MirTerminator.Call(
                    new MethodId(2),
                    [new MirOperand.Move(new LocalId(FirstReference)), new MirOperand.Move(AnyOwner())],
                    AnyInteger(),
                    AnyBlock(),
                    NextSpan()),
            };
        }

        private Place AnyInteger()
        {
            while (random.Next(2) == 0)
            {
                var (place, type) = AnyPart(new Place(AnyOwner()), _owned);
                if (type == MirType.Int32)
                {
                    return place;
                }
            }

            return N;
        }

        /// <summary>A method that only ends the scope of its parameters.</summary>
        private static MirMethod Callee(int id, string name, MirType returnType, params MirType[] parameters)
        {
            MirStatement[] result = returnType == MirType.Void ? [] : [new MirStatement.Assign(new Place(LocalId.Return), One)];
            return new MirMethod(
                new MethodId(id),
                name,
                returnType,
                parameters.Length,
                [
                    new MirLocal(LocalId.Return, returnType, MirLocalKind.Return, null),
                    .. parameters.Select((type, i) => new MirLocal(new LocalId(i + 1), type, MirLocalKind.Parameter, $"p{i}")),
                ],
                [new MirBlock([.. result, .. parameters.Select((_, i) => new MirStatement.StorageDead(new LocalId(i + 1)))], new MirTerminator.Return())]);
        }

        private static ImmutableArray<MirBlock> KeepReachable(MirBlock[] blocks)
        {
            var order = new List<int> { 0 };
            for (int i = 0; i < order.Count; i++)
            {
                order.AddRange(blocks[order[i]].Terminator.Successors.Select(s => s.Index).Distinct().Except(order).ToArray());
            }

            BlockId Renumber(BlockId id) => new(order.IndexOf(id.Index));
            return
            [
                .. order.Select(i => blocks[i] with
                {
                    Terminator = blocks[i].Terminator switch
                    {
                        MirTerminator.Goto jump => new MirTerminator.Goto(Renumber(jump.Target)),
                        MirTerminator.CondBranch branch => branch with { IfTrue = Renumber(branch.IfTrue), IfFalse = Renumber(branch.IfFalse) },
                        MirTerminator.Call call => call with { Next = Renumber(call.Next) },
                        var other => other,
                    },
                }),
            ];
        }
    }

    private enum Effect
    {
        Read,
        Write,
        Move,
        BorrowShared,
        BorrowExclusive,
        End,
    }

    /// <param name="Place">What is accessed, or the reference whose scope ends.</param>
    /// <param name="Reference">The reference that is bound by a borrow.</param>
    private readonly record struct Step(Effect Effect, Place Place, int Line, LocalId Reference = default);

    private static IEnumerable<Step> Steps(MirBlock block, MirMethod method)
    {
        foreach (var statement in block.Statements)
        {
            switch (statement)
            {
                case MirStatement.StorageDead dead when IsReference(dead.Local, method):
                    yield return new Step(Effect.End, new Place(dead.Local), 0);
                    break;
                case MirStatement.CheckIndex check:
                    foreach (var step in Access(Effect.Read, check.Place, check.Span))
                    {
                        yield return step;
                    }

                    break;
                case MirStatement.Replace replace:
                    foreach (var step in Operand(replace.Value, replace.Span).Concat(Access(Effect.Write, replace.Destination, replace.Span)))
                    {
                        yield return step;
                    }

                    break;
                case MirStatement.Assign { Value: MirRvalue.Borrow borrow } assign:
                    foreach (var step in Access(borrow.IsExclusive ? Effect.BorrowExclusive : Effect.BorrowShared, borrow.Place, assign.Span))
                    {
                        yield return step.Effect == Effect.Read ? step : step with { Reference = assign.Destination.Root };
                    }

                    break;
                case MirStatement.Assign assign:
                    var read = assign.Value switch
                    {
                        MirRvalue.Use use => Operand(use.Operand, assign.Span),
                        MirRvalue.Construct construct => construct.Fields.SelectMany(f => Operand(f, assign.Span)),
                        MirRvalue.AllocateArray allocate => Operand(allocate.Length, assign.Span),
                        MirRvalue.LengthOf length => Access(Effect.Read, length.Place, assign.Span),
                        var value => throw new InvalidOperationException($"{value}"),
                    };
                    foreach (var step in read.Concat(Access(Effect.Write, assign.Destination, assign.Span)))
                    {
                        yield return step;
                    }

                    break;
            }
        }

        if (block.Terminator is MirTerminator.Call call)
        {
            foreach (var step in call.Arguments.SelectMany(a => Operand(a, call.Span)))
            {
                yield return step;
            }

            foreach (var argument in call.Arguments.Cast<MirOperand.Move>().Where(a => IsReference(a.Source, method)))
            {
                yield return new Step(Effect.End, new Place(argument.Source), 0);
            }

            foreach (var step in call.Destination is { } destination ? Access(Effect.Write, destination, call.Span) : [])
            {
                yield return step;
            }
        }
    }

    private static IEnumerable<Step> Operand(MirOperand operand, SourceSpan? span) => operand switch
    {
        MirOperand.Copy copy => Access(Effect.Read, copy.Place, span),
        MirOperand.Move move => [new Step(Effect.Move, new Place(move.Source), span!.StartLine)],
        _ => [],
    };

    private static IEnumerable<Step> Access(Effect effect, Place place, SourceSpan? span) =>
        place.Indexes.Select(i => new Step(Effect.Read, new Place(i), span!.StartLine)).Append(new Step(effect, place, span!.StartLine));

    /// <summary>One contains the other. All indexes are the same variable here.</summary>
    private static bool IsRelated(Place a, Place b) => a.Root == b.Root && a.Path.Zip(b.Path).All(p => p.First == p.Second);

    /// <param name="IsExact">
    /// Whether every block always starts with the same references bound, each is bound when it is used or ended, none is
    /// left at the end, and none ends before another one that was borrowed through it.
    /// </param>
    private sealed record Expectation(string[] Diagnostics, bool IsExact)
    {
        public static Expectation Of(MirMethod method)
        {
            var steps = method.Blocks.Select(b => Steps(b, method).ToArray()).ToArray();
            var borrows = steps.SelectMany(s => s).Where(s => s.Reference.Index > 0).ToArray();
            var found = new HashSet<string>();

            // For every use of an owner, whether some path reaches it with the owner live, and whether some path does without.
            var seen = new Dictionary<Step, (bool Live, bool Dead)>();
            bool isExact = true;
            var visited = new HashSet<(int Block, long Live, long Bound)> { (0, 0, 0) };
            var pending = new Stack<(int Block, long Live, long Bound)>(visited);
            while (pending.TryPop(out var state))
            {
                var (block, live, bound) = state;
                foreach (var step in steps[block])
                {
                    var root = step.Place.Root;
                    long bit = 1L << root.Index;
                    var loans = borrows.Where(b => (bound & (1L << b.Reference.Index)) != 0 && IsRelated(b.Place, step.Place)).ToArray();
                    if (step.Effect == Effect.End)
                    {
                        isExact &= (bound & bit) != 0 && loans.Length == 0;
                        bound &= ~bit;
                        continue;
                    }

                    if (step.Effect is Effect.Read or Effect.BorrowShared ? loans.Any(l => l.Effect == Effect.BorrowExclusive) : loans.Length > 0)
                    {
                        string code = step.Effect switch
                        {
                            Effect.Move => DiagnosticCodes.MoveWhileBorrowed,
                            Effect.BorrowShared or Effect.BorrowExclusive => DiagnosticCodes.ConflictingBorrow,
                            _ => DiagnosticCodes.AccessWhileBorrowed,
                        };
                        found.Add($"{code} at {step.Line}");
                    }

                    if (step.Reference.Index > 0)
                    {
                        isExact &= (bound & (1L << step.Reference.Index)) == 0;
                        bound |= 1L << step.Reference.Index;
                    }

                    if (IsReference(root, method))
                    {
                        isExact &= (bound & bit) != 0;
                    }
                    else if (method.Locals[root.Index].Type.IsOwner)
                    {
                        bool isAssigned = step is { Effect: Effect.Write, Place.IsLocal: true };
                        if (!isAssigned)
                        {
                            var (wasLive, wasDead) = seen.GetValueOrDefault(step);
                            seen[step] = (wasLive || (live & bit) != 0, wasDead || (live & bit) == 0);
                        }

                        live = isAssigned ? live | bit : step.Effect == Effect.Move ? live & ~bit : live;
                    }
                }

                isExact &= method.Blocks[block].Terminator is not MirTerminator.Return || bound == 0;
                foreach (var successor in method.Blocks[block].Terminator.Successors.Where(s => visited.Add((s.Index, live, bound))))
                {
                    pending.Push((successor.Index, live, bound));
                }
            }

            isExact &= visited.Select(v => (v.Block, v.Bound)).Distinct().GroupBy(v => v.Block).All(g => g.Count() == 1);
            foreach (var (step, (live, _)) in seen.Where(s => s.Value.Dead))
            {
                found.Add($"{(live ? DiagnosticCodes.MaybeMoved : DiagnosticCodes.UseAfterMove)} at {step.Line}");
            }

            return new Expectation([.. found.Order(StringComparer.Ordinal)], isExact);
        }
    }

    /// <summary>Memory with one cell for every int, owner or reference: the variables, or the fields of one object.</summary>
    private sealed class Storage(int size)
    {
        /// <summary>An owned <see cref="Storage"/>, a <see cref="Reference"/>, or null for an int and for nothing.</summary>
        public object?[] Cells { get; } = new object?[size];

        public bool IsFreed { get; set; }
    }

    private readonly record struct Address(Storage Storage, int Cell)
    {
        public object? Content
        {
            get => Storage.Cells[Cell];
            set => Storage.Cells[Cell] = value;
        }

        /// <summary>The cell and everything that it owns.</summary>
        public IEnumerable<Address> Region() => Content is Storage owned
            ? Enumerable.Range(0, owned.Cells.Length).SelectMany(i => new Address(owned, i).Region()).Prepend(this)
            : [this];
    }

    /// <param name="Parent">The reference through which the place was borrowed.</param>
    private sealed record Reference(Address Target, bool IsShared, Reference? Parent);

    /// <summary>Runs a random path and checks every access against the objects and references that exist at that moment.</summary>
    private sealed class ModelMachine(MirMethod method)
    {
        private readonly Storage _variables = new(method.Locals.Length);
        private int _objects;

        public void Run(Random random)
        {
            int block = 0;
            for (int steps = 0; steps < 60; steps++)
            {
                foreach (var statement in method.Blocks[block].Statements)
                {
                    Execute(statement);
                }

                switch (method.Blocks[block].Terminator)
                {
                    case MirTerminator.Return:
                        Assert.Equal(0, _objects);
                        Assert.Empty(References());
                        return;
                    case MirTerminator.Call call:
                        // The callee frees its owners while it can still use its references.
                        foreach (var argument in call.Arguments.Cast<MirOperand.Move>().OrderBy(a => a.Source.Index >= FirstReference))
                        {
                            if (IsReference(argument.Source, method))
                            {
                                var place = new Place(argument.Source).Referent();
                                Access(place, isWrite: method.Locals[argument.Source.Index].Type.Kind == MirTypeKind.ExclusiveReference, isWhole: true);
                            }
                            else
                            {
                                Free(Take(argument.Source));
                            }
                        }

                        foreach (var argument in call.Arguments.Cast<MirOperand.Move>().Where(a => IsReference(a.Source, method)))
                        {
                            End(argument.Source);
                        }

                        if (call.Destination is { } destination)
                        {
                            Access(destination, isWrite: true);
                        }

                        block = call.Next.Index;
                        break;
                    case MirTerminator.CondBranch branch:
                        block = (random.Next(2) == 0 ? branch.IfTrue : branch.IfFalse).Index;
                        break;
                    case MirTerminator.Goto jump:
                        block = jump.Target.Index;
                        break;
                }
            }
        }

        private IEnumerable<Reference> References() => _variables.Cells.OfType<Reference>();

        private void Execute(MirStatement statement)
        {
            switch (statement)
            {
                case MirStatement.Drop drop:
                    Free(Take(drop.Owner));
                    break;
                case MirStatement.StorageDead dead:
                    End(dead.Local);
                    break;
                case MirStatement.CheckIndex check:
                    Access(check.Place, isWrite: false);
                    break;
                case MirStatement.Replace replace:
                    var value = Evaluate(new MirRvalue.Use(replace.Value));
                    var cell = Access(replace.Destination, isWrite: true, isWhole: true).Target;
                    var previous = Assert.IsType<Storage>(cell.Content);
                    cell.Content = value;
                    Free(previous);
                    break;
                case MirStatement.Assign { Value: MirRvalue.Borrow borrow } assign:
                    var (target, through) = Access(borrow.Place, isWrite: borrow.IsExclusive, isWhole: true);
                    Assert.False(
                        borrow.Place.IsLocal && method.Locals[borrow.Place.Root.Index].Type.IsOwner && target.Content is null, "nothing is borrowed");
                    Assert.Null(_variables.Cells[assign.Destination.Root.Index]);
                    _variables.Cells[assign.Destination.Root.Index] = new Reference(target, !borrow.IsExclusive, through);
                    break;
                case MirStatement.Assign assign:
                    var result = Evaluate(assign.Value);
                    var destination = Access(assign.Destination, isWrite: true).Target;
                    Assert.True(destination.Content is null, "a live owner is overwritten");
                    destination.Content = result;
                    break;
                default:
                    Assert.Fail($"unexpected {statement}");
                    break;
            }
        }

        private Storage? Evaluate(MirRvalue value)
        {
            switch (value)
            {
                case MirRvalue.Use { Operand: MirOperand.Move move }:
                    return Take(move.Source);
                case MirRvalue.Use { Operand: MirOperand.Copy copy }:
                    Access(copy.Place, isWrite: false);
                    return null;
                case MirRvalue.LengthOf length:
                    Assert.False(Assert.IsType<Storage>(Access(length.Place, isWrite: false).Target.Content).IsFreed);
                    return null;
                case MirRvalue.AllocateArray { Length: MirOperand.Copy length }:
                    Access(length.Place, isWrite: false);
                    _objects++;
                    return new Storage(1);
                case MirRvalue.Construct construct:
                    var created = new Storage(construct.Fields.Length);
                    for (int i = 0; i < construct.Fields.Length; i++)
                    {
                        created.Cells[i] = Evaluate(new MirRvalue.Use(construct.Fields[i]));
                    }

                    _objects++;
                    return created;
                default:
                    return null;
            }
        }

        private Storage Take(LocalId owner)
        {
            var cell = Access(new Place(owner), isWrite: true, isWhole: true).Target;
            var owned = Assert.IsType<Storage>(cell.Content);
            cell.Content = null;
            return owned;
        }

        private void End(LocalId reference)
        {
            var ended = Assert.IsType<Reference>(_variables.Cells[reference.Index]);
            Assert.DoesNotContain(References(), r => ReferenceEquals(r.Parent, ended));
            _variables.Cells[reference.Index] = null;
        }

        private void Free(Storage instance)
        {
            Assert.False(instance.IsFreed, "an object is freed twice");
            Assert.DoesNotContain(References(), r => ReferenceEquals(r.Target.Storage, instance));
            instance.IsFreed = true;
            _objects--;
            foreach (var owned in instance.Cells.OfType<Storage>())
            {
                Free(owned);
            }
        }

        /// <summary>
        /// Checks that the storage exists, that no exclusive reference is bypassed, and that nothing is written while a
        /// shared reference can read it. Returns the storage, and the reference through which it was reached.
        /// </summary>
        /// <param name="isWhole">Whether everything that the place owns is accessed too.</param>
        private (Address Target, Reference? Through) Access(Place place, bool isWrite, bool isWhole = false)
        {
            foreach (var index in place.Indexes)
            {
                Access(new Place(index), isWrite: false);
            }

            var target = new Address(_variables, place.Root.Index);
            Reference? through = null;
            foreach (var projection in place.Path)
            {
                if (projection is MirProjection.Referent)
                {
                    through = Assert.IsType<Reference>(target.Content);
                    target = through.Target;
                    Assert.False(target.Storage.IsFreed, $"{place} refers to a freed object");
                }
                else
                {
                    var container = Assert.IsType<Storage>(target.Content);
                    Assert.False(container.IsFreed, $"{place} is in a freed object");
                    target = new Address(container, projection is MirProjection.Field field ? field.Id.Index : 0);
                }
            }

            var accessed = isWhole ? target.Region().ToHashSet() : [target];
            foreach (var other in References().Where(r => !IsOnTheWay(r) && r.Target.Region().Any(accessed.Contains)))
            {
                Assert.True(other.IsShared && !isWrite, $"{(isWrite ? "write to" : "read of")} {place} while another reference refers to it");
            }

            return (target, through);

            bool IsOnTheWay(Reference other)
            {
                for (var reference = through; reference is not null; reference = reference.Parent)
                {
                    if (ReferenceEquals(reference, other))
                    {
                        return true;
                    }
                }

                return false;
            }
        }
    }
}

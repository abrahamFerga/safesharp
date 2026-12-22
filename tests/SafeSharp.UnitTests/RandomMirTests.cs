using System.Collections.Immutable;
using System.Globalization;
using SafeSharp.Analysis;
using SafeSharp.IR;

namespace SafeSharp.UnitTests;

/// <summary>
/// Property test of ownership and borrow analysis on random control flow graphs, including irreducible ones that no C#
/// source produces. The expected results come from visiting every reachable combination of block, live owners and bound
/// references, which is exact but exponential in the number of locals. Accepted programs then run on a model heap along
/// random paths. For owners that can be null, the combinations also contain the moved parts and what is known about null,
/// and the model heap notices if a program could see a difference from C#. Set SAFESHARP_MIR_SEED and SAFESHARP_MIR_COUNT
/// to explore other programs than seeds 0 to 3,999; the bounds that guard the generator grow with the count, from 4,000.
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
    private static readonly MirType Node = MirType.Nullable(MirType.Owner(new ClassId(2)));
    private static readonly Place C = new(new LocalId(1));
    private static readonly ImmutableArray<MirClass> Classes =
    [
        new(new ClassId(0), "Box", [new MirField("Value", MirType.Int32), new MirField("Other", MirType.Int32)]),
        new(new ClassId(1), "Pair", [new MirField("Number", MirType.Int32), new MirField("First", Box), new MirField("Second", Box)]),
        new(new ClassId(2), "Node", [new MirField("Number", MirType.Int32), new MirField("First", Node), new MirField("Second", Node)]),
    ];

    public enum Shape
    {
        /// <summary>The three owners own objects with two fields.</summary>
        Objects,
        Arrays,

        /// <summary>The three owners own objects that own two more.</summary>
        Nested,

        /// <summary>The three owners are null or nodes of trees.</summary>
        Nullable,
    }

    /// <param name="marksEnds">
    /// Whether <see cref="ReferenceLiveness"/> decides where references end. Otherwise they end at random places, which
    /// also tests programs that no frontend creates.
    /// </param>
    [Theory]
    [InlineData(Shape.Objects, 0, 500, false)]
    [InlineData(Shape.Arrays, 0, 500, false)]
    [InlineData(Shape.Nested, 0, 500, false)]
    [InlineData(Shape.Objects, 2, 100, false)]
    [InlineData(Shape.Arrays, 2, 100, false)]
    [InlineData(Shape.Nested, 2, 100, false)]
    [InlineData(Shape.Nested, 3, 50, false)]
    [InlineData(Shape.Nullable, 0, 500, false)]
    [InlineData(Shape.Nullable, 2, 100, false)]
    [InlineData(Shape.Nullable, 3, 50, false)]
    [InlineData(Shape.Objects, 2, 100, true)]
    [InlineData(Shape.Arrays, 2, 100, true)]
    [InlineData(Shape.Nested, 2, 100, true)]
    [InlineData(Shape.Nested, 3, 50, true)]
    [InlineData(Shape.Nullable, 2, 100, true)]
    [InlineData(Shape.Nullable, 3, 50, true)]
    public void Analysis_is_exact_and_accepted_programs_are_memory_safe(Shape shape, int referenceCount, int minimumAccepted, bool marksEnds)
    {
        int firstSeed = Setting("SAFESHARP_MIR_SEED", 0);
        int count = Setting("SAFESHARP_MIR_COUNT", 4_000);
        int accepted = 0;
        int skipped = 0;
        int withoutProof = 0;
        for (int seed = firstSeed; seed < firstSeed + count; seed++)
        {
            var outcome = Check(shape, referenceCount, seed, marksEnds);
            accepted += outcome.IsAccepted ? 1 : 0;
            skipped += outcome.IsSkipped ? 1 : 0;
            withoutProof += outcome.NeedsProof ? 1 : 0;
        }

        // Guards against a generator that only explores one side, for every 4,000 programs. Fewer say too little.
        if (count >= 4_000)
        {
            int Scaled(int bound) => (int)((long)bound * count / 4_000);
            Assert.InRange(accepted, Scaled(minimumAccepted), Scaled(3_600));
            Assert.InRange(skipped, 0, shape == Shape.Nullable ? Scaled(40) : 0);
            Assert.True(shape != Shape.Nullable || withoutProof > Scaled(100), $"only {withoutProof} programs need a proof that they do not have");
        }

        static int Setting(string name, int defaultValue) =>
            Environment.GetEnvironmentVariable(name) is { Length: > 0 } value ? int.Parse(value, CultureInfo.InvariantCulture) : defaultValue;
    }

    /// <summary>Programs that failed once, outside the default seeds.</summary>
    [Theory]
    [InlineData(Shape.Nullable, 2, 74_352)]
    [InlineData(Shape.Nullable, 3, 57_554)]
    public void Programs_that_failed_once_pass(Shape shape, int referenceCount, int seed)
    {
        // A hold through a reference that is rebound before the hold ends.
        var statements = new Generator(new Random(seed), shape, referenceCount).Generate().Methods[0].Blocks.SelectMany(b => b.Statements).ToArray();
        Assert.Contains(statements, s => s is MirStatement.Rebind rebind
            && statements.Any(h => h is MirStatement.Assign { Value: MirRvalue.Hold hold } && hold.Place.Root == rebind.Reference));
        Assert.True(Check(shape, referenceCount, seed, marksEnds: false).IsRun);
    }

    /// <summary>
    /// <c>o = new Node(1, new Node(1, null, null), null)</c>, a hold of <c>o!!.1</c>, then <c>o = null</c>. C# would fail
    /// when it uses the loaded object; the model heap must report the hold instead.
    /// </summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void The_model_reports_a_hold_whose_way_became_null(bool isAnalyzed)
    {
        var o = new LocalId(1);
        var hold = new LocalId(2);
        var inner = new LocalId(3);
        var wrapped = new LocalId(4);
        var outer = new LocalId(5);
        var nothing = new MirOperand.ConstNull(Node);
        MirLocal Temporary(LocalId id, MirType type) => new(id, type, MirLocalKind.Temporary, null);
        var method = new MirMethod(
            new MethodId(0),
            "Program.Main()",
            MirType.Int32,
            ParameterCount: 0,
            [
                new MirLocal(new LocalId(0), MirType.Int32, MirLocalKind.Return, null),
                new MirLocal(o, Node, MirLocalKind.User, "o"),
                new MirLocal(hold, MirType.Hold, MirLocalKind.User, "r"),
                Temporary(inner, Node.Element!),
                Temporary(wrapped, Node),
                Temporary(outer, Node.Element!),
            ],
            [
                new MirBlock(
                    [
                        new MirStatement.Assign(new Place(inner), new MirRvalue.Construct(new ClassId(2), [MirOperand.ConstInt32(1), nothing, nothing])),
                        new MirStatement.Assign(new Place(wrapped), new MirRvalue.Wrap(inner)),
                        new MirStatement.Assign(new Place(outer), new MirRvalue.Construct(new ClassId(2), [MirOperand.ConstInt32(1), new MirOperand.Move(wrapped), nothing])),
                        new MirStatement.Assign(new Place(o), new MirRvalue.Wrap(outer)),
                        new MirStatement.Assign(new Place(hold), new MirRvalue.Hold(new Place(o).NonNull(isAsserted: true).Field(new FieldId(1)))),
                        new MirStatement.Replace(new Place(o), nothing),
                        new MirStatement.StorageDead(hold),
                        new MirStatement.Drop(o),
                    ],
                    new MirTerminator.Return()),
            ]);

        var e = Assert.ThrowsAny<Xunit.Sdk.XunitException>(() => new ModelMachine(method, isAnalyzed).Run(new Random(0)));
        Assert.Contains("hold", e.Message, StringComparison.Ordinal);
    }

    /// <param name="IsRun">Whether the model heap ran the program.</param>
    /// <param name="NeedsProof">Whether the null analysis cannot prove the claims of an accepted program.</param>
    private readonly record struct Outcome(bool IsSkipped, bool IsRun, bool IsAccepted, bool NeedsProof);

    private static Outcome Check(Shape shape, int referenceCount, int seed, bool marksEnds)
    {
        var random = new Random(seed);
        var program = new Generator(random, shape, referenceCount).Generate();
        Assert.Empty(MirVerifier.CheckLowered(program));
        if (marksEnds)
        {
            program = ReferenceLiveness.Run(program);
            Assert.Empty(MirVerifier.CheckLowered(program));
            CheckEnds(program, seed);
        }

        var result = OwnershipAnalysis.Run(program);
        var diagnostics = result.Diagnostics.AddRange(BorrowAnalysis.Run(program));

        if (Expectation.Of(program.Methods[0]) is not { } expected)
        {
            return new Outcome(IsSkipped: true, IsRun: false, IsAccepted: false, NeedsProof: false);
        }

        string[] actual = Lines(diagnostics);
        string Difference() => $"seed {seed}: expected [{string.Join(", ", expected.Diagnostics)}], actual [{string.Join(", ", actual)}]\n{Print(program)}";
        if (shape == Shape.Nullable)
        {
            // The model does not distinguish whether a part was moved on every path.
            Assert.True(WithoutCertainty(expected.Diagnostics).SetEquals(WithoutCertainty(actual)), Difference());
        }
        else
        {
            Assert.True(expected.Diagnostics.SequenceEqual(actual), Difference());
        }

        bool isProven = true;
        if (shape == Shape.Nullable && diagnostics.IsEmpty)
        {
            string[] unproven = Lines(NullAnalysis.Run(program));
            Assert.True(
                expected.Unproven.SequenceEqual(unproven),
                $"seed {seed}: expected [{string.Join(", ", expected.Unproven)}], actual [{string.Join(", ", unproven)}]\n{Print(program)}");
            isProven = unproven.Length == 0;
        }

        if (!diagnostics.IsEmpty)
        {
            // The verifier must find every wrong loan on its own.
            Assert.False(
                result.Program is { } invalid && MirVerifier.TryVerify(invalid, out _, out _),
                $"seed {seed}: the verifier accepts\n{Print(program)}");
            return new Outcome(IsSkipped: false, IsRun: false, IsAccepted: false, NeedsProof: false);
        }

        // Lexical scopes always give every block one set of bound references, but these graphs may not.
        var elaborated = result.Program!;
        bool isValid = MirVerifier.TryVerify(elaborated, out _, out var errors);
        Assert.True(isValid == expected.IsExact, $"seed {seed}: {string.Join('\n', errors)}\n{Print(elaborated)}");
        for (int mutation = 0; isValid && mutation < 4; mutation++)
        {
            CheckMutant(elaborated, random, seed);
        }

        for (int walk = 0; isValid && walk < 20; walk++)
        {
            try
            {
                new ModelMachine(elaborated.Methods[0], isProven).Run(random);
            }
            catch (Xunit.Sdk.XunitException e)
            {
                Assert.Fail($"seed {seed}: {e.Message}\n{Print(elaborated)}");
            }
        }

        return new Outcome(IsSkipped: false, IsRun: isValid, IsAccepted: isValid && isProven, NeedsProof: !isProven);

        static string[] Lines(IEnumerable<CompilerDiagnostic> diagnostics) =>
            [.. diagnostics.Select(d => $"{d.Code} at {d.Span!.StartLine}").Distinct().Order(StringComparer.Ordinal)];

        static HashSet<string> WithoutCertainty(IEnumerable<string> diagnostics) =>
            [.. diagnostics.Select(d => d.Replace(DiagnosticCodes.MaybeMoved, DiagnosticCodes.UseAfterMove, StringComparison.Ordinal))];
    }

    /// <summary>
    /// Follows every path. Before every statement, something further on must be able to use each bound reference, and
    /// after the end of a reference, nothing must. Holds end where the generator put it, and a reference has to last until
    /// the end of every hold behind it.
    /// </summary>
    private static void CheckEnds(MirProgram program, int seed)
    {
        var method = program.Methods[0];

        // By block and statement. The last one is the terminator.
        var steps = method.Blocks
            .Select(b => b.Statements
                .Select(s => new MirBlock([s], new MirTerminator.Return()))
                .Append(new MirBlock([], b.Terminator))
                .Select(s => Steps(s, method).ToArray())
                .ToArray())
            .ToArray();
        var references = method.Locals.Where(l => l.Type.IsReference).Select(l => l.Id).ToArray();
        var heldThrough = steps.SelectMany(b => b).SelectMany(s => s).Where(s => s.Effect == Effect.Hold).ToLookup(s => s.Reference, s => s.Place.Root);
        var visited = new HashSet<(int Block, long Bound)> { (0, 0) };
        var pending = new Stack<(int Block, long Bound)>(visited);
        while (pending.TryPop(out var state))
        {
            var (block, bound) = state;
            for (int i = 0; i < steps[block].Length; i++)
            {
                LocalId[] ended = [.. steps[block][i].Where(s => s.Effect == Effect.End).Select(s => s.Place.Root).Where(references.Contains)];
                bool isEnd = ended.Length > 0 && i < steps[block].Length - 1;
                foreach (var reference in references.Where(r => (bound & (1L << r.Index)) != 0 && !isEnd))
                {
                    Assert.True(CanUse(reference, block, i), $"seed {seed}: {reference} should end before statement {i} of bb{block}\n{Print(program)}");
                }

                foreach (var step in steps[block][i].Where(s => s.Reference.Index > 0))
                {
                    bound |= 1L << step.Reference.Index;
                }

                foreach (var reference in ended)
                {
                    bound &= ~(1L << reference.Index);
                    Assert.False(isEnd && CanUse(reference, block, i + 1), $"seed {seed}: {reference} ends too early in bb{block}\n{Print(program)}");
                }
            }

            foreach (var successor in method.Blocks[block].Terminator.Successors)
            {
                if (visited.Add((successor.Index, bound)))
                {
                    pending.Push((successor.Index, bound));
                }
            }
        }

        bool CanUse(LocalId reference, int block, int statement)
        {
            var seen = new HashSet<int>();
            var next = new Stack<(int Block, int Statement)>([(block, statement)]);
            while (next.TryPop(out var start))
            {
                bool isBound = false;
                foreach (var step in steps[start.Block].Skip(start.Statement).SelectMany(s => s))
                {
                    if (step.Effect == Effect.End ? heldThrough[step.Place.Root].Contains(reference) : step.Place.Root == reference)
                    {
                        return true;
                    }

                    if (step.Reference == reference)
                    {
                        isBound = true;
                        break;
                    }
                }

                foreach (var successor in method.Blocks[start.Block].Terminator.Successors.Where(b => !isBound && seen.Add(b.Index)))
                {
                    next.Push((successor.Index, 0));
                }
            }

            return false;
        }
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
                new ModelMachine(mutant.Methods[0], isAnalyzed: false).Run(random);
            }
            catch (Xunit.Sdk.XunitException e)
            {
                Assert.Fail($"seed {seed}: the verifier accepts a program where {e.Message}\n{Print(mutant)}");
            }
        }
    }

    /// <summary>The program with the line of every statement of the main method, which the diagnostics name.</summary>
    private static string Print(MirProgram program)
    {
        var lines = new Queue<int?>(program.Methods[0].Blocks.SelectMany(b => b.Statements
            .Select(s => s switch
            {
                MirStatement.Assign assign => assign.Span?.StartLine,
                MirStatement.Replace replace => replace.Span?.StartLine,
                MirStatement.Check check => check.Span?.StartLine,
                MirStatement.Rebind rebind => rebind.Span?.StartLine,
                _ => null,
            })
            .Append((b.Terminator as MirTerminator.Call)?.Span?.StartLine)));
        string text = MirPrinter.Print(program);
        int start = text.IndexOf("  bb0:", StringComparison.Ordinal);
        return text[..start] + string.Join('\n', text[start..].Split('\n').Select(l =>
            l.StartsWith("    ", StringComparison.Ordinal) && lines.TryDequeue(out var line) ? $"{line,6}{l}" : l));
    }

    private static bool IsReference(LocalId local, MirMethod method) => method.Locals[local.Index].Type.IsLoan;

    /// <summary>
    /// <c>int Main()</c> with a bool, an int, three owners and some references. All but the references are initialized at
    /// the start, as C# definite assignment guarantees for everything that is used.
    /// </summary>
    private sealed class Generator(Random random, Shape shape, int referenceCount)
    {
        private static readonly Place N = new(new LocalId(Integer));
        private readonly MirType _owned = shape switch { Shape.Objects => Box, Shape.Arrays => MirType.Int32Array, Shape.Nested => Pair, _ => Node };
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

            // No block may jump to the entry block: it would initialize the owners again.
            var terminators = Enumerable.Range(0, blockCount).Select(_ => RandomTerminator(blockCount)).ToArray();
            var tests = terminators.Select(t => shape == Shape.Nullable && t is MirTerminator.CondBranch branch ? InsertNullTest(branch, bodies) : []).ToArray();
            for (int i = 0; i < blockCount; i++)
            {
                var terminator = terminators[i];
                IEnumerable<MirStatement> scopeEnds = terminator is MirTerminator.Return
                    ? Enumerable.Range(FirstOwner, OwnerCount).Select(o => new MirStatement.StorageDead(new LocalId(o)))
                    : [];
                blocks[i] = new MirBlock([.. bodies[i].SelectMany(s => s), .. tests[i], .. scopeEnds], terminator);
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
        /// <param name="depth">The deeper an owner is, the more often it is null.</param>
        private void AssignNew(Place destination, MirType type, int depth = 0)
        {
            MirRvalue value = type.Kind switch
            {
                MirTypeKind.Array => new MirRvalue.AllocateArray(MirType.Int32, new MirOperand.Copy(N)),
                MirTypeKind.Nullable when random.Next(4) <= depth => new MirRvalue.Use(new MirOperand.ConstNull(type)),
                MirTypeKind.Nullable => new MirRvalue.Wrap(NewTemporary(type.Element!, depth)),
                _ => new MirRvalue.Construct(type.Class, [.. Classes[type.Class.Index].Fields.Select(f =>
                    f.Type.IsOwner ? new MirOperand.Move(NewTemporary(f.Type, depth + 1)) : MirOperand.ConstInt32(1)).ToArray()]),
            };
            Assign(destination, value);
        }

        private LocalId NewTemporary(MirType type, int depth = 0)
        {
            var temporary = AddLocal(type, MirLocalKind.Temporary, null);
            AssignNew(new Place(temporary), type, depth);
            return temporary;
        }

        /// <summary>
        /// The comparison with null that decides a branch, and something behind it that needs the result. Without it, few
        /// programs would prove anything.
        /// </summary>
        private MirStatement[] InsertNullTest(MirTerminator.CondBranch branch, List<MirStatement[]>[] bodies)
        {
            var (place, type) = AnyPart(new Place(AnyOwner()), _owned);
            if (!type.IsNullable)
            {
                return [];
            }

            Access(place.NonNull().Field(new FieldId(0)), MirType.Int32, canWrite: true);
            var body = bodies[branch.IfFalse.Index];
            body.Insert(random.Next(body.Count + 1), TakeStatements());
            Assign(C, new MirRvalue.IsNull(place));
            return TakeStatements();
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
                    if (type.IsNullable)
                    {
                        (place, type) = (place.NonNull(isAsserted: random.Next(5) > 0), type.Element!);
                    }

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
                    _statements.Add(new MirStatement.Check(place, NextSpan()));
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
            else if (type.IsNullable && canWrite && !place.IsLocal && random.Next(2) == 0)
            {
                // The previous object is freed first, so the new one must not be a part of it. The compiler uses a temporary.
                int other = (place.Root.Index - FirstOwner + random.Next(1, OwnerCount)) % OwnerCount;
                Assign(new Place(new LocalId(FirstOwner + (other + OwnerCount) % OwnerCount)), new MirRvalue.Take(place));
                if (random.Next(2) == 0)
                {
                    _statements.Add(new MirStatement.Replace(place, new MirOperand.Move(AnyOwner()), NextSpan()));
                }
            }
            else if (type.IsNullable)
            {
                Assign(C, new MirRvalue.IsNull(place));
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
                case 0 when shape == Shape.Nullable && random.Next(4) == 0:
                    var owner = AddLocal(_owned.Element!, MirLocalKind.Temporary, null);
                    Assign(new Place(owner), new MirRvalue.Unwrap(AnyOwner()));
                    Assign(new Place(AnyOwner()), new MirRvalue.Wrap(owner));
                    break;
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
            if (parent?.Type.IsReference == false)
            {
                parent = null;
            }

            var (place, type) = parent is not null ? AnyPart(new Place(parent.Id).Referent(), parent.Type.Referent)
                : random.Next(4) == 0 ? (N, MirType.Int32)
                : AnyPart(new Place(AnyOwner()), _owned);
            bool isExclusive = parent?.Type.Kind != MirTypeKind.SharedReference && random.Next(2) == 0;
            bool isWidened = false;
            if (type.IsNullable && random.Next(4) == 0)
            {
                // The object of an owner that can be null.
                (place, type) = (place.NonNull(isAsserted: random.Next(5) > 0), type.Element!);
                isWidened = !isExclusive && random.Next(2) == 0;
                type = isWidened ? MirType.Nullable(type) : type;
            }

            // References come directly after the int, before all temporaries. Calls need the first one.
            var reference = new LocalId(FirstReference + number);
            bool isHold = number > 0 && type.IsOwner && place == place.WithoutNonNull() && random.Next(4) == 0;
            var referenceType = isHold ? MirType.Hold : MirType.Reference(type, isExclusive);
            InsertLocal(new MirLocal(reference, referenceType, MirLocalKind.User, $"r{number}"), bodies);
            Assign(new Place(reference), isHold ? new MirRvalue.Hold(place) : new MirRvalue.Borrow(place, isExclusive, isWidened));
            var borrow = TakeStatements();
            MirStatement[] use = isHold ? [] : UseReference();
            MirStatement[] end = [new MirStatement.StorageDead(reference)];

            var home = bodies[random.Next(bodies.Length)];
            int start = random.Next(home.Count + 1);
            home.Insert(start, borrow);
            int middle = random.Next(start + 1, home.Count + 1);
            home.Insert(middle, use);
            if (!isHold && type.IsNullable && random.Next(2) == 0)
            {
                var part = new Place(reference).Referent().NonNull(isAsserted: random.Next(5) > 0).Field(new FieldId(random.Next(1, 3)));
                home.Insert(middle, [new MirStatement.Rebind(reference, part, NextSpan())]);
                home.Insert(middle, UseReference());
                middle += 2;
            }

            if (random.Next(4) > 0)
            {
                home.Insert(random.Next(middle + 1, home.Count + 1), end);
            }
            else
            {
                var other = bodies[random.Next(bodies.Length)];
                other.Insert(random.Next(other.Count + 1), end);
            }

            MirStatement[] UseReference()
            {
                var (used, usedType) = AnyPart(new Place(reference).Referent(), type);
                Access(used, usedType, isExclusive);
                return TakeStatements();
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
                        MirRvalue.Wrap wrap => new MirRvalue.Wrap(Shift(wrap.Source)),
                        MirRvalue.Unwrap unwrap => new MirRvalue.Unwrap(Shift(unwrap.Source)),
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
        Hold,

        /// <summary>The reference refers to another place now.</summary>
        Rebind,
        End,
    }

    /// <param name="Place">What is accessed, or the reference whose scope ends.</param>
    /// <param name="Reference">The reference or hold that is bound by a borrow.</param>
    /// <param name="Target">Where the same owner can be found at the end of the statement, for a move or a borrow.</param>
    /// <param name="Object">The place that certainly has an object at the end of the statement.</param>
    /// <param name="NeedsObject">Whether the owner must not be null.</param>
    private readonly record struct Step(
        Effect Effect,
        Place Place,
        int Line,
        LocalId Reference = default,
        (Place From, Place To)? Target = null,
        Place? Object = null,
        bool NeedsObject = false);

    private static IEnumerable<Step> Steps(MirBlock block, MirMethod method)
    {
        foreach (var statement in block.Statements)
        {
            switch (statement)
            {
                case MirStatement.StorageDead dead when IsReference(dead.Local, method):
                    yield return new Step(Effect.End, new Place(dead.Local), 0);
                    break;
                case MirStatement.Check check:
                    foreach (var step in Access(Effect.Read, check.Place, check.Span))
                    {
                        yield return step;
                    }

                    break;
                case MirStatement.Replace replace:
                    foreach (var step in Operand(replace.Value, replace.Span, replace.Destination).Concat(Access(Effect.Write, replace.Destination, replace.Span)))
                    {
                        yield return step;
                    }

                    break;
                case MirStatement.Rebind rebind:
                    bool isExclusive = method.Locals[rebind.Reference.Index].Type.Kind == MirTypeKind.ExclusiveReference;
                    yield return new Step(isExclusive ? Effect.BorrowExclusive : Effect.BorrowShared, rebind.Place, rebind.Span!.StartLine)
                    {
                        Target = (rebind.Place, new Place(rebind.Reference).Referent()),
                    };
                    yield return new Step(Effect.Rebind, new Place(rebind.Reference), rebind.Span!.StartLine);
                    break;
                case MirStatement.Assign { Value: MirRvalue.Hold hold } assign:
                    yield return new Step(Effect.Hold, hold.Place, assign.Span!.StartLine, assign.Destination.Root);
                    break;
                case MirStatement.Assign { Value: MirRvalue.Borrow borrow } assign:
                    var referent = assign.Destination.Referent();
                    foreach (var step in Access(borrow.IsExclusive ? Effect.BorrowExclusive : Effect.BorrowShared, borrow.Place, assign.Span))
                    {
                        yield return step.Effect == Effect.Read ? step : step with
                        {
                            Reference = assign.Destination.Root,
                            Target = (borrow.Place, borrow.IsWidened ? referent.NonNull() : referent),
                            Object = borrow.IsWidened ? referent : null,
                        };
                    }

                    break;
                case MirStatement.Assign assign:
                    var read = assign.Value switch
                    {
                        MirRvalue.Use use => Operand(use.Operand, assign.Span, assign.Destination),
                        MirRvalue.IsNull test => Access(Effect.Read, test.Place, assign.Span),
                        MirRvalue.Take take => Access(Effect.Move, take.Place, assign.Span).Select(s => s with { Target = (take.Place, assign.Destination) }),
                        MirRvalue.Wrap wrap =>
                        [
                            new Step(Effect.Move, new Place(wrap.Source), assign.Span!.StartLine)
                            {
                                Target = (new Place(wrap.Source), assign.Destination.NonNull()),
                                Object = assign.Destination,
                            },
                        ],
                        MirRvalue.Unwrap unwrap =>
                        [
                            new Step(Effect.Move, new Place(unwrap.Source), assign.Span!.StartLine)
                            {
                                Target = (new Place(unwrap.Source).NonNull(), assign.Destination),
                                NeedsObject = true,
                            },
                        ],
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

    private static IEnumerable<Step> Operand(MirOperand operand, SourceSpan? span, Place? target = null) => operand switch
    {
        MirOperand.Copy copy => Access(Effect.Read, copy.Place, span),
        MirOperand.Move move => [new Step(Effect.Move, new Place(move.Source), span!.StartLine, Target: target is { } to ? (new Place(move.Source), to) : null)],
        _ => [],
    };

    private static IEnumerable<Step> Access(Effect effect, Place place, SourceSpan? span) =>
        place.Indexes.Select(i => new Step(Effect.Read, new Place(i), span!.StartLine)).Append(new Step(effect, place, span!.StartLine));

    /// <summary>The place whose comparison with null decides where the block goes.</summary>
    private static Place? NullTest(MirBlock block) => block is
    {
        Terminator: MirTerminator.CondBranch,
        Statements: [.., MirStatement.Assign { Value: MirRvalue.IsNull { Place: var place }, Destination: var destination }],
    }
        && destination == C ? place : null;

    /// <summary>One contains the other. All indexes are the same variable here.</summary>
    private static bool IsRelated(Place a, Place b) => a.Root == b.Root && a.Path.Zip(b.Path).All(p => p.First == p.Second);

    /// <param name="IsExact">
    /// Whether every block always starts with the same references bound and the same loans, each reference is bound when it
    /// is used or ended, none is left at the end, and none ends before a hold of something behind it.
    /// </param>
    /// <param name="Unproven">The uses of owners that can be null, if there are no other diagnostics.</param>
    private sealed record Expectation(string[] Diagnostics, bool IsExact, string[] Unproven)
    {
        /// <summary>What one path knows about owners that can be null.</summary>
        private sealed class Knowledge
        {
            /// <summary>The parts without an owner, the line of the move, and the variable that has the owner now.</summary>
            private readonly SortedList<string, (Place Place, int Line, LocalId? Holder)> _missing = new(StringComparer.Ordinal);
            private readonly SortedList<string, Place> _objects = new(StringComparer.Ordinal);

            /// <summary>What the end of the statement makes true.</summary>
            private readonly List<Place> _moved = [];
            private readonly List<string> _held = [];
            private (Place Place, int Line)? _taken;

            public Knowledge()
            {
            }

            private Knowledge(Knowledge other)
            {
                _missing = new(other._missing, StringComparer.Ordinal);
                _objects = new(other._objects, StringComparer.Ordinal);
            }

            public string Key => string.Join(' ', _missing.Select(m => $"{m.Key}:{m.Value.Line}:{m.Value.Holder}")) + "|" + string.Join(' ', _objects.Keys);

            /// <summary>The same for a path that goes on where a place is null or is not.</summary>
            public Knowledge Branch(Place? tested, bool isNull)
            {
                var result = new Knowledge(this);
                if (tested is { } place && !isNull)
                {
                    result.AddObject(place);
                }
                else if (tested is { IsLocal: true } holder)
                {
                    foreach (string part in _missing.Where(m => m.Value.Holder == holder.Root).Select(m => m.Key))
                    {
                        result._missing.Remove(part);
                    }
                }

                return result;
            }

            /// <summary>Returns whether the step uses a place that has no owner, and reports the line of unproven uses.</summary>
            public bool Apply(Step step, MirMethod method, Action<int> reportUnproven, Action<int> reportLost)
            {
                var place = step.Place;
                var root = new Place(place.Root);
                bool isMove = step.Effect == Effect.Move;
                if (step.Effect is Effect.End or Effect.Rebind)
                {
                    foreach (var (part, line, _) in _missing.Values.Where(m => m.Place.IsWithin(root)))
                    {
                        reportLost(line);
                    }

                    Forget(root, isAlsoMissing: true);
                    Finish(target: null);
                    return false;
                }

                for (int i = 0; i < place.Path.Length; i++)
                {
                    if (place.Path[i] is MirProjection.NonNull { IsAsserted: var isAsserted } && !IsObject(place.Prefix(i)))
                    {
                        if (!isAsserted)
                        {
                            reportUnproven(step.Line);
                        }

                        AddObject(place.Prefix(i));
                    }
                }

                if (step.NeedsObject && !IsObject(place))
                {
                    reportUnproven(step.Line);
                }

                // A reference in a call gives the method everything behind it.
                var used = isMove && IsReference(place.Root, method) ? place.Referent() : place;
                bool isBroken = _missing.Values.Any(m => step.Effect == Effect.Write
                    ? place.IsWithin(m.Place) && place != m.Place
                    : used.IsWithin(m.Place) || (step.Effect is not (Effect.Read or Effect.Hold) && m.Place.IsWithin(used)));
                if (step.Target is { } target)
                {
                    _moved.AddRange(_objects.Values.Where(o => o.IsWithin(target.From)).Select(o => o.Rebase(target.From, target.To)));
                }

                if (step.Object is { } created)
                {
                    _moved.Add(created);
                }

                if (isMove || (step.Effect == Effect.BorrowExclusive && place.IsLocal))
                {
                    foreach (string part in _missing.Where(m => place.IsLocal && m.Value.Holder == place.Root).Select(m => m.Key).ToArray())
                    {
                        _missing[part] = _missing[part] with { Holder = null };
                        if (isMove && step.Target is { } next && next.To.WithoutNonNull().IsLocal)
                        {
                            _held.Add(part);
                        }
                    }
                }

                if (isMove || step.Effect is Effect.Write or Effect.BorrowExclusive)
                {
                    Forget(place, isAlsoMissing: step.Effect != Effect.BorrowExclusive);
                }

                if (isMove && !place.IsLocal)
                {
                    _taken = (place, step.Line);
                }

                if (step.Reference.Index > 0)
                {
                    Forget(new Place(step.Reference), isAlsoMissing: true);
                }

                if (step.Effect == Effect.Write || step.Reference.Index > 0)
                {
                    Finish(step.Effect == Effect.Write ? place : null);
                }

                return isBroken;
            }

            private bool IsObject(Place place) => _objects.ContainsKey(KeyOf(place));

            private void AddObject(Place place) => _objects[KeyOf(place)] = place;

            /// <summary>The same for proven and asserted parts.</summary>
            private static string KeyOf(Place place) => place.ToString().Replace("!!", "!", StringComparison.Ordinal);

            private void Forget(Place container, bool isAlsoMissing)
            {
                foreach (string key in _objects.Where(o => o.Value.IsWithin(container)).Select(o => o.Key).ToArray())
                {
                    _objects.Remove(key);
                }

                foreach (string key in _missing.Where(m => isAlsoMissing && m.Value.Place.IsWithin(container)).Select(m => m.Key).ToArray())
                {
                    _missing.Remove(key);
                }
            }

            private void Finish(Place? target)
            {
                if (target is { IsLocal: true } written)
                {
                    foreach (string part in _missing.Where(m => m.Value.Holder == written.Root).Select(m => m.Key).ToArray())
                    {
                        _missing[part] = _missing[part] with { Holder = null };
                    }

                    foreach (string part in _held.Where(_missing.ContainsKey))
                    {
                        _missing[part] = _missing[part] with { Holder = written.Root };
                    }
                }

                if (_taken is { } taken)
                {
                    _missing[KeyOf(taken.Place)] = (taken.Place, taken.Line, target?.Root);
                }

                _moved.ForEach(AddObject);
                _moved.Clear();
                _held.Clear();
                _taken = null;
            }
        }

        private const int MaximumStates = 4_000;
        private const int MaximumKeyLength = 500;
        private const int MaximumReferences = 3;

        /// <summary>The bits for all loans that one reference can hold.</summary>
        private const long AllLoans = (1L << MaximumReferences) - 1;

        /// <summary>The bit that says whether a reference holds the loan that another one, or it itself, was bound with.</summary>
        private static long Loan(LocalId holder, LocalId origin) => 1L << (MaximumReferences * (holder.Index - FirstReference) + origin.Index - FirstReference);

        /// <summary>
        /// Returns null if there are too many combinations. Their number has no limit if a loop puts an object that is
        /// known not to be null into another one, again and again.
        /// </summary>
        public static Expectation? Of(MirMethod method)
        {
            var steps = method.Blocks.Select(b => Steps(b, method).ToArray()).ToArray();
            var borrows = steps.SelectMany(s => s).Where(s => s.Reference.Index > 0).ToArray();
            var found = new HashSet<string>();
            var unproven = new HashSet<string>();

            // For every use of an owner, whether some path reaches it with the owner live, and whether some path does without.
            var seen = new Dictionary<Step, (bool Live, bool Dead)>();
            bool isExact = true;
            var visited = new HashSet<(int Block, long Live, long Bound, long Held, string Known)> { (0, 0, 0, 0, new Knowledge().Key) };
            var pending = new Stack<(int Block, long Live, long Bound, long Held, Knowledge Known)>([(0, 0, 0, 0, new Knowledge())]);
            while (pending.TryPop(out var state))
            {
                if (visited.Count > MaximumStates || state.Known.Key.Length > MaximumKeyLength)
                {
                    return null;
                }

                var (block, live, bound, held, known) = state;
                known = known.Branch(null, isNull: false);
                foreach (var step in steps[block])
                {
                    var root = step.Place.Root;
                    long bit = 1L << root.Index;
                    if (known.Apply(
                        step,
                        method,
                        line => unproven.Add($"{DiagnosticCodes.MayBeNull} at {line}"),
                        line => found.Add($"{DiagnosticCodes.MoveOutOfBorrow} at {line}")))
                    {
                        found.Add($"{DiagnosticCodes.UseAfterMove} at {step.Line}");
                    }

                    if (step.Effect == Effect.Rebind)
                    {
                        isExact &= (bound & bit) != 0;
                        continue;
                    }

                    // A hold only protects the way to the owner, so it does not matter what happens inside the object.
                    var loans = borrows.Where(b => Enumerable.Range(FirstReference, MaximumReferences).Any(h => (held & Loan(new LocalId(h), b.Reference)) != 0)
                        && (b.Effect == Effect.Hold ? b.Place.IsWithin(step.Place.WithoutNonNull())
                            : step.Effect == Effect.Hold ? step.Place.IsWithin(b.Place.WithoutNonNull())
                            : IsRelated(b.Place, step.Place))).ToArray();
                    if (step.Effect == Effect.End)
                    {
                        isExact &= (bound & bit) != 0 && !loans.Any(l => l.Effect == Effect.Hold);
                        bound &= ~bit;
                        held &= ~(Loan(root, new LocalId(FirstReference)) * AllLoans);
                        foreach (var behind in borrows.Where(b => b.Place.Root == root))
                        {
                            for (int holder = FirstReference; holder < FirstReference + MaximumReferences; holder++)
                            {
                                held &= ~Loan(new LocalId(holder), behind.Reference);
                            }
                        }

                        continue;
                    }

                    if (step.Effect is Effect.Read or Effect.BorrowShared or Effect.Hold ? loans.Any(l => l.Effect == Effect.BorrowExclusive) : loans.Length > 0)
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
                        held |= Loan(step.Reference, step.Reference);
                        if (step.Effect != Effect.Hold && IsReference(root, method))
                        {
                            // Everything that the other reference holds.
                            long inherited = (held >> (MaximumReferences * (root.Index - FirstReference))) & AllLoans;
                            held |= inherited << (MaximumReferences * (step.Reference.Index - FirstReference));
                        }
                    }

                    if (IsReference(root, method))
                    {
                        isExact &= (bound & bit) != 0;
                    }
                    else if (method.Locals[root.Index] is { Type.IsOwner: true, Kind: not MirLocalKind.Temporary })
                    {
                        bool isAssigned = step is { Effect: Effect.Write, Place.IsLocal: true };
                        if (!isAssigned)
                        {
                            var (wasLive, wasDead) = seen.GetValueOrDefault(step);
                            seen[step] = (wasLive || (live & bit) != 0, wasDead || (live & bit) == 0);
                        }

                        live = isAssigned ? live | bit : step is { Effect: Effect.Move, Place.IsLocal: true } ? live & ~bit : live;
                    }
                }

                isExact &= method.Blocks[block].Terminator is not MirTerminator.Return || bound == 0;
                Place? tested = NullTest(method.Blocks[block]);
                foreach (var (position, successor) in method.Blocks[block].Terminator.Successors.Index())
                {
                    var next = known.Branch(tested, isNull: position == 0);
                    if (visited.Add((successor.Index, live, bound, held, next.Key)))
                    {
                        pending.Push((successor.Index, live, bound, held, next));
                    }
                }
            }

            isExact &= visited.Select(v => (v.Block, v.Bound, v.Held)).Distinct().GroupBy(v => v.Block).All(g => g.Count() == 1);
            foreach (var (step, (live, _)) in seen.Where(s => s.Value.Dead))
            {
                found.Add($"{(live ? DiagnosticCodes.MaybeMoved : DiagnosticCodes.UseAfterMove)} at {step.Line}");
            }

            return new Expectation([.. found.Order(StringComparer.Ordinal)], isExact, [.. unproven.Order(StringComparer.Ordinal)]);
        }
    }

    /// <summary>An owner that is null, in C# as well.</summary>
    private static readonly object Null = new();

    /// <summary>An owner that is null, although C# still has the moved object there.</summary>
    private static readonly object MovedPart = new();

    /// <summary>The program ended because of null.</summary>
    private sealed class FailureException : Exception;

    /// <summary>Memory with one cell for every int, owner or reference: the variables, or the fields of one object.</summary>
    private sealed class Storage(int size)
    {
        /// <summary>
        /// An owned <see cref="Storage"/>, <see cref="Null"/>, <see cref="MovedPart"/>, a <see cref="Reference"/>, a
        /// <see cref="Holding"/>, or null for an int and for nothing.
        /// </summary>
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

    /// <summary>The place must have the same owner when the hold ends.</summary>
    /// <param name="Way">
    /// The reference at the start of the place, as it was when the hold began. A rebind lets the reference refer to a part
    /// of what it referred to, but moves no owner, so the hold still keeps the one that it found then.
    /// </param>
    private sealed record Holding(Place Place, object? Owner, Reference? Way);

    /// <summary>Runs a random path and checks every access against the objects and references that exist at that moment.</summary>
    /// <param name="isAnalyzed">
    /// Whether the analyses accept the program, and not only the verifier. Then nothing may depend on a moved part, and
    /// there must be an object wherever the program does not claim it.
    /// </param>
    private sealed class ModelMachine(MirMethod method, bool isAnalyzed)
    {
        private readonly Storage _variables = new(method.Locals.Length);
        private int _objects;
        private bool _isNull;

        public void Run(Random random)
        {
            try
            {
                RunToEnd(random);
            }
            catch (FailureException)
            {
                // Like on .NET, if the program claims that there is an object.
            }
        }

        private void RunToEnd(Random random)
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
                                Free(Take(argument.Source, isWhole: true));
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
                        bool isTrue = NullTest(method.Blocks[block]) is null ? random.Next(2) == 0 : _isNull;
                        block = (isTrue ? branch.IfTrue : branch.IfFalse).Index;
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
                    Free(Take(drop.Owner, isWhole: false));
                    break;
                case MirStatement.StorageDead dead:
                    End(dead.Local);
                    break;
                case MirStatement.Check check:
                    Access(check.Place, isWrite: false);
                    break;
                case MirStatement.Replace replace:
                    var value = Evaluate(new MirRvalue.Use(replace.Value));
                    var cell = Access(replace.Destination, isWrite: true, isWhole: true, isReplaced: true).Target;
                    var previous = cell.Content;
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
                case MirStatement.Rebind rebind:
                    var bound = Assert.IsType<Reference>(_variables.Cells[rebind.Reference.Index]);
                    _variables.Cells[rebind.Reference.Index] = bound with { Target = Access(rebind.Place, isWrite: !bound.IsShared, isWhole: true).Target };
                    break;
                case MirStatement.Assign { Value: MirRvalue.Hold hold } assign:
                    Assert.Null(_variables.Cells[assign.Destination.Root.Index]);
                    _variables.Cells[assign.Destination.Root.Index] = new Holding(
                        hold.Place, Access(hold.Place, isWrite: false).Target.Content, _variables.Cells[hold.Place.Root.Index] as Reference);
                    break;
                case MirStatement.Assign assign:
                    var result = Evaluate(assign.Value);
                    var destination = Access(assign.Destination, isWrite: true, isReplaced: true).Target;
                    Assert.True(destination.Content is null, "a live owner is overwritten");
                    destination.Content = result;
                    break;
                default:
                    Assert.Fail($"unexpected {statement}");
                    break;
            }
        }

        private object? Evaluate(MirRvalue value)
        {
            switch (value)
            {
                case MirRvalue.Use { Operand: MirOperand.Move move }:
                    return Take(move.Source, isWhole: true);
                case MirRvalue.Use { Operand: MirOperand.ConstNull }:
                    return Null;
                case MirRvalue.Wrap wrap:
                    return Assert.IsType<Storage>(Take(wrap.Source, isWhole: true));
                case MirRvalue.Unwrap unwrap:
                    object unwrapped = Take(unwrap.Source, isWhole: true);
                    Assert.True(unwrapped is Storage || !isAnalyzed, "null is proven to be an object");
                    return unwrapped is Storage ? unwrapped : throw new FailureException();
                case MirRvalue.IsNull test:
                    object? tested = Access(test.Place, isWrite: false).Target.Content;
                    Assert.NotNull(tested);
                    _isNull = tested is not Storage;
                    return null;
                case MirRvalue.Take take:
                    var taken = Access(take.Place, isWrite: true, isWhole: true).Target;
                    object? part = taken.Content;
                    Assert.NotNull(part);
                    taken.Content = part is Storage && isAnalyzed ? MovedPart : Null;
                    return part is Storage ? part : Null;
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

        /// <param name="isWhole">Whether something can use the parts of the object afterwards.</param>
        private object Take(LocalId owner, bool isWhole)
        {
            var cell = Access(new Place(owner), isWrite: true, isWhole: true, isReplaced: !isWhole).Target;
            var owned = cell.Content;
            Assert.True(owned is Storage || ReferenceEquals(owned, Null), "nothing is moved");
            cell.Content = null;
            return owned!;
        }

        private void End(LocalId reference)
        {
            if (_variables.Cells[reference.Index] is Holding holding)
            {
                // Through the reference as it was then, while it still exists.
                var root = new Address(_variables, holding.Place.Root.Index);
                var current = root.Content;
                root.Content = holding.Way is not null && current is Reference ? holding.Way : current;
                try
                {
                    Assert.Same(holding.Owner, Access(holding.Place, isWrite: false).Target.Content);
                }
                catch (FailureException)
                {
                    // Not a failure of the program: the end of a hold is no operation of C#.
                    Assert.Fail($"the way to the hold of {holding.Place} is null when it ends");
                }
                finally
                {
                    root.Content = current;
                }

                _variables.Cells[reference.Index] = null;
                return;
            }

            Assert.IsType<Reference>(_variables.Cells[reference.Index]);
            _variables.Cells[reference.Index] = null;
        }

        private void Free(object? owner)
        {
            if (owner is not Storage instance)
            {
                return;
            }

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
        /// <param name="isReplaced">Whether the previous content does not matter.</param>
        private (Address Target, Reference? Through) Access(Place place, bool isWrite, bool isWhole = false, bool isReplaced = false)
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
                else if (projection is MirProjection.NonNull { IsAsserted: var isAsserted })
                {
                    Assert.NotNull(target.Content);
                    Assert.False(ReferenceEquals(target.Content, MovedPart), $"{place} sees a moved part");
                    Assert.True(isAsserted || !isAnalyzed || target.Content is Storage, $"null in {place} is proven to be an object");
                    if (target.Content is not Storage)
                    {
                        throw new FailureException();
                    }
                }
                else
                {
                    var container = Assert.IsType<Storage>(target.Content);
                    Assert.False(container.IsFreed, $"{place} is in a freed object");
                    target = new Address(container, projection is MirProjection.Field field ? field.Id.Index : 0);
                }
            }

            var accessed = isWhole ? target.Region().ToHashSet() : [target];
            Assert.DoesNotContain(accessed, a => !isReplaced && ReferenceEquals(a.Content, MovedPart));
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

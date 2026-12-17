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
    private const int ReferenceCount = 2;
    private static readonly MirOperand Condition = new MirOperand.Copy(new Place(new LocalId(1)));
    private static readonly MirRvalue One = new MirRvalue.Use(new MirOperand.ConstInt32(1));

    [Theory]
    [InlineData(false, false, 400)]
    [InlineData(true, false, 100)]
    [InlineData(false, true, 400)]
    [InlineData(true, true, 80)]
    public void Analysis_is_exact_and_accepted_programs_are_memory_safe(bool hasReferences, bool hasArrays, int minimumAccepted)
    {
        int accepted = 0;
        for (int seed = 0; seed < 4_000; seed++)
        {
            var random = new Random(seed);
            var program = Generate(random, hasReferences, hasArrays);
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
    /// <c>int Main()</c> with a bool, an int, three owners and two references. All but the references are initialized at
    /// the start, as C# definite assignment guarantees for everything that is used. The owners own either objects of a
    /// class or arrays, whose elements are accessed with the int as the index.
    /// </summary>
    private static MirProgram Generate(Random random, bool hasReferences, bool hasArrays)
    {
        var owned = hasArrays ? MirType.Int32Array : MirType.Owner(new ClassId(0));
        var integer = new Place(new LocalId(Integer));
        int line = 0;
        SourceSpan NextSpan() => new("random", ++line, 1, line, 2);
        MirStatement Assign(Place destination, MirRvalue value) => new MirStatement.Assign(destination, value, NextSpan());
        MirStatement Read(Place source) => Assign(new Place(LocalId.Return), new MirRvalue.Use(new MirOperand.Copy(source)));
        LocalId AnyOwner() => new(FirstOwner + random.Next(OwnerCount));
        Place AnyField() => hasArrays ? new(AnyOwner(), Index: integer.Root) : new(AnyOwner(), new FieldId(0));
        MirStatement New(LocalId owner) => Assign(
            new Place(owner), hasArrays ? new MirRvalue.AllocateArray(new MirOperand.Copy(integer)) : new MirRvalue.Allocate(new ClassId(0)));

        int blockCount = random.Next(1, 9);
        var bodies = new List<MirStatement>[blockCount];
        for (int i = 0; i < blockCount; i++)
        {
            bodies[i] = [];
            for (int n = random.Next(3); n > 0; n--)
            {
                bodies[i].Add(random.Next(hasReferences ? 6 : 4) switch
                {
                    0 => New(AnyOwner()),
                    1 => Assign(new Place(AnyOwner()), new MirRvalue.Use(new MirOperand.Move(AnyOwner()))),
                    2 => Assign(AnyField(), One),
                    3 when hasArrays && random.Next(2) == 0 => Assign(new Place(LocalId.Return), new MirRvalue.ArrayLength(AnyOwner())),
                    3 => Read(AnyField()),
                    4 => Assign(integer, One),
                    _ => Read(integer),
                });
            }
        }

        bool[] isExclusive = [.. Enumerable.Range(0, ReferenceCount).Select(_ => random.Next(2) == 0)];
        for (int i = 0; hasReferences && i < ReferenceCount; i++)
        {
            var reference = new LocalId(FirstReference + i);
            var borrowed = random.Next(3) == 0 ? integer : AnyField();
            MirStatement borrow = Assign(new Place(reference), new MirRvalue.Borrow(borrowed, isExclusive[i]));
            var referent = new Place(reference, IsReferent: true);
            var use = isExclusive[i] && random.Next(2) == 0 ? Assign(referent, One) : Read(referent);
            var end = new MirStatement.StorageDead(reference);
            var home = bodies[random.Next(blockCount)];
            int start = random.Next(home.Count + 1);
            home.Insert(start, borrow);
            int middle = random.Next(start + 1, home.Count + 1);
            home.Insert(middle, use);
            if (random.Next(2) == 0)
            {
                home.Insert(random.Next(middle + 1, home.Count + 1), end);
            }
            else
            {
                var other = bodies[random.Next(blockCount)];
                other.Insert(random.Next(other.Count + 1), end);
            }
        }

        var blocks = new MirBlock[blockCount];
        for (int i = 0; i < blockCount; i++)
        {
            // No block may jump to the entry block: it would initialize the owners again.
            BlockId AnyBlock() => new(random.Next(1, blockCount));
            MirTerminator terminator = blockCount == 1 ? new MirTerminator.Return() : random.Next(hasReferences ? 7 : 6) switch
            {
                0 => new MirTerminator.Goto(AnyBlock()),
                1 or 2 => new MirTerminator.CondBranch(Condition, AnyBlock(), AnyBlock()),
                3 or 4 => new MirTerminator.Call(new MethodId(1), [new MirOperand.Move(AnyOwner())], null, AnyBlock(), NextSpan()),
                5 => new MirTerminator.Return(),
                _ => new MirTerminator.Call(
                    new MethodId(2),
                    [new MirOperand.Move(new LocalId(FirstReference)), new MirOperand.Move(AnyOwner())],
                    random.Next(2) == 0 ? integer : AnyField(),
                    AnyBlock(),
                    NextSpan()),
            };
            MirStatement[] initializations = i > 0 ? [] :
            [
                new MirStatement.Assign(new Place(LocalId.Return), One),
                new MirStatement.Assign(new Place(new LocalId(1)), new MirRvalue.Use(new MirOperand.ConstBool(true))),
                new MirStatement.Assign(integer, One),
                .. Enumerable.Range(FirstOwner, OwnerCount).Select(o => New(new LocalId(o))),
            ];
            IEnumerable<MirStatement> scopeEnds = terminator is MirTerminator.Return
                ? Enumerable.Range(FirstOwner, OwnerCount).Select(o => new MirStatement.StorageDead(new LocalId(o)))
                : [];
            blocks[i] = new MirBlock([.. initializations, .. bodies[i], .. scopeEnds], terminator);
        }

        var references = isExclusive.Select(e => MirType.Reference(MirType.Int32, e)).ToArray();
        return new MirProgram(
            [new MirClass(new ClassId(0), "Box", [new MirField("Value", MirType.Int32)])],
            [
                new MirMethod(
                    new MethodId(0),
                    "Program.Main()",
                    MirType.Int32,
                    ParameterCount: 0,
                    [
                        new MirLocal(LocalId.Return, MirType.Int32, MirLocalKind.Return, null),
                        new MirLocal(new LocalId(1), MirType.Bool, MirLocalKind.User, "c"),
                        .. Enumerable.Range(0, OwnerCount).Select(i => new MirLocal(new LocalId(FirstOwner + i), owned, MirLocalKind.User, $"o{i}")),
                        new MirLocal(new LocalId(Integer), MirType.Int32, MirLocalKind.User, "n"),
                        .. references.Select((type, i) => new MirLocal(new LocalId(FirstReference + i), type, MirLocalKind.User, $"r{i}")),
                    ],
                    KeepReachable(blocks)),
                Callee(1, "Program.Take(owner)", MirType.Void, owned),
                Callee(2, "Program.Use(reference,owner)", MirType.Int32, references[0], owned),
            ],
            new MethodId(0));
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

    private enum Effect
    {
        Read,
        Write,
        Move,
        Replace,
        AssignToItself,
        BorrowShared,
        BorrowExclusive,

        /// <summary>The referent is read or written.</summary>
        UseReference,
        EndReference,
    }

    /// <param name="Local">The root variable, or the reference for the last two effects.</param>
    /// <param name="Reference">The reference that is bound by a borrow.</param>
    private readonly record struct Step(Effect Effect, int Local, int Line, bool IsField = false, int Reference = 0);

    private static IEnumerable<Step> Steps(MirBlock block)
    {
        foreach (var statement in block.Statements)
        {
            if (statement is MirStatement.StorageDead dead && dead.Local.Index >= FirstReference)
            {
                yield return new Step(Effect.EndReference, dead.Local.Index, 0);
            }

            if (statement is not MirStatement.Assign { Span.StartLine: var line } assign)
            {
                continue;
            }

            if (assign is { Destination: { IsOwned: false } self, Value: MirRvalue.Use { Operand: MirOperand.Move own } } && own.Source == self.Root)
            {
                yield return new Step(Effect.AssignToItself, self.Root.Index, line);
                continue;
            }

            switch (assign.Value)
            {
                case MirRvalue.Borrow borrow:
                    foreach (var step in IndexReads(borrow.Place, line))
                    {
                        yield return step;
                    }

                    var effect = borrow.IsExclusive ? Effect.BorrowExclusive : Effect.BorrowShared;
                    yield return new Step(effect, borrow.Place.Root.Index, line, borrow.Place.IsOwned, assign.Destination.Root.Index);
                    continue;
                case MirRvalue.Use { Operand: MirOperand.Move move }:
                    yield return new Step(Effect.Move, move.Source.Index, line);
                    break;
                case MirRvalue.Use { Operand: MirOperand.Copy copy }:
                    foreach (var step in Accesses(copy.Place, Effect.Read, line))
                    {
                        yield return step;
                    }

                    break;
                case MirRvalue.AllocateArray { Length: MirOperand.Copy length }:
                    foreach (var step in Accesses(length.Place, Effect.Read, line))
                    {
                        yield return step;
                    }

                    break;
                case MirRvalue.ArrayLength length:
                    yield return new Step(Effect.Read, length.Array.Index, line, IsField: true);
                    break;
            }

            foreach (var step in assign.Destination.Root == LocalId.Return ? [] : Accesses(assign.Destination, Effect.Write, line))
            {
                yield return step;
            }
        }

        if (block.Terminator is MirTerminator.Call call)
        {
            int line = call.Span!.StartLine;
            foreach (var argument in call.Arguments.Cast<MirOperand.Move>())
            {
                yield return new Step(argument.Source.Index < FirstReference ? Effect.Move : Effect.UseReference, argument.Source.Index, line);
            }

            foreach (var argument in call.Arguments.Cast<MirOperand.Move>().Where(a => a.Source.Index >= FirstReference))
            {
                yield return new Step(Effect.EndReference, argument.Source.Index, line);
            }

            foreach (var step in call.Destination is { } destination ? Accesses(destination, Effect.Write, line) : [])
            {
                yield return step;
            }
        }
    }

    private static IEnumerable<Step> IndexReads(Place place, int line) =>
        place.Index is { } index ? [new Step(Effect.Read, index.Index, line)] : [];

    private static IEnumerable<Step> Accesses(Place place, Effect effect, int line)
    {
        if (place.IsReferent)
        {
            effect = Effect.UseReference;
        }
        else if (effect == Effect.Write && place is { IsOwned: false, Root.Index: < Integer })
        {
            effect = Effect.Replace;
        }

        return IndexReads(place, line).Append(new Step(effect, place.Root.Index, line, place.IsOwned));
    }

    /// <param name="IsExact">
    /// Whether every block always starts with the same references bound, each is bound when it is used or ended, and
    /// none is left at the end.
    /// </param>
    private sealed record Expectation(string[] Diagnostics, bool IsExact)
    {
        public static Expectation Of(MirMethod method)
        {
            var borrows = method.Blocks.SelectMany(Steps).Where(s => s.Effect is Effect.BorrowShared or Effect.BorrowExclusive).ToArray();
            var found = new HashSet<string>();

            // For every use of an owner, whether some path reaches it with the owner live, and whether some path does without.
            var seen = new Dictionary<Step, (bool Live, bool Dead)>();
            bool isExact = true;
            var visited = new HashSet<(int Block, int Live, int Bound)> { (0, 0, 0) };
            var pending = new Stack<(int Block, int Live, int Bound)>(visited);
            while (pending.TryPop(out var state))
            {
                var (block, live, bound) = state;
                foreach (var step in Steps(method.Blocks[block]))
                {
                    int bit = 1 << step.Local;
                    if (step.Effect is Effect.UseReference or Effect.EndReference)
                    {
                        isExact &= (bound & bit) != 0;
                        bound = step.Effect == Effect.EndReference ? bound & ~bit : bound;
                        continue;
                    }

                    var loans = borrows.Where(b => b.Local == step.Local && (bound & (1 << b.Reference)) != 0).ToArray();
                    if (step.Effect is Effect.Read or Effect.BorrowShared ? loans.Any(l => l.Effect == Effect.BorrowExclusive) : loans.Length > 0)
                    {
                        found.UnionWith(LoanErrors(step.Effect).Select(code => $"{code} at {step.Line}"));
                    }

                    if (step.Reference > 0)
                    {
                        isExact &= (bound & (1 << step.Reference)) == 0;
                        bound |= 1 << step.Reference;
                    }

                    if (step.Local < Integer)
                    {
                        var (wasLive, wasDead) = seen.GetValueOrDefault(step);
                        seen[step] = (wasLive || (live & bit) != 0, wasDead || (live & bit) == 0);
                        live = step.Effect switch
                        {
                            Effect.Move => live & ~bit,
                            Effect.Replace or Effect.AssignToItself => live | bit,
                            _ => live,
                        };
                    }
                }

                isExact &= method.Blocks[block].Terminator is not MirTerminator.Return || bound == 0;
                foreach (var successor in method.Blocks[block].Terminator.Successors.Where(s => visited.Add((s.Index, live, bound))))
                {
                    pending.Push((successor.Index, live, bound));
                }
            }

            isExact &= visited.Select(v => (v.Block, v.Bound)).Distinct().GroupBy(v => v.Block).All(g => g.Count() == 1);
            foreach (var (step, (live, dead)) in seen)
            {
                if (step.Effect switch { Effect.Replace => live && !dead, Effect.AssignToItself => true, _ => dead })
                {
                    string code = !dead ? DiagnosticCodes.OverwrittenOwner : live ? DiagnosticCodes.MaybeMoved : DiagnosticCodes.UseAfterMove;
                    found.Add($"{code} at {step.Line}");
                }
            }

            return new Expectation([.. found.Order(StringComparer.Ordinal)], isExact);
        }

        private static string[] LoanErrors(Effect effect) => effect switch
        {
            Effect.Move => [DiagnosticCodes.MoveWhileBorrowed],
            Effect.AssignToItself => [DiagnosticCodes.MoveWhileBorrowed, DiagnosticCodes.AccessWhileBorrowed],
            Effect.BorrowShared or Effect.BorrowExclusive => [DiagnosticCodes.ConflictingBorrow],
            _ => [DiagnosticCodes.AccessWhileBorrowed],
        };
    }

    /// <summary>Runs a random path and checks every access against the objects and references that exist at that moment.</summary>
    private sealed class ModelMachine(MirMethod method)
    {
        /// <summary>The object that each owner owns.</summary>
        private readonly Dictionary<int, int> _held = [];

        /// <summary>The storage that each bound reference reaches: an object, or 0 for the int variable.</summary>
        private readonly Dictionary<int, int> _targets = [];
        private readonly HashSet<int> _alive = [];
        private int _allocated;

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
                        Assert.Empty(_alive);
                        Assert.Empty(_targets);
                        return;
                    case MirTerminator.Call call:
                        // The callee frees its owners while it can still use its references.
                        foreach (var owner in call.Arguments.Cast<MirOperand.Move>().Where(a => a.Source.Index < Integer))
                        {
                            Free(Take(owner.Source));
                        }

                        foreach (var reference in call.Arguments.Cast<MirOperand.Move>().Where(a => a.Source.Index >= FirstReference))
                        {
                            Assert.True(_targets.Remove(reference.Source.Index), $"{reference} is not bound");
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

        private void Execute(MirStatement statement)
        {
            switch (statement)
            {
                case MirStatement.Drop drop:
                    Free(Take(drop.Owner));
                    break;
                case MirStatement.StorageDead dead:
                    Assert.True(_targets.Remove(dead.Local.Index), $"{dead.Local} is not bound");
                    break;
                case MirStatement.Assign { Value: MirRvalue.Allocate or MirRvalue.AllocateArray } allocation:
                    if (allocation.Value is MirRvalue.AllocateArray { Length: MirOperand.Copy length })
                    {
                        Access(length.Place, isWrite: false);
                    }

                    Assert.True(_held.TryAdd(allocation.Destination.Root.Index, ++_allocated), "a live owner is overwritten");
                    _alive.Add(_allocated);
                    break;
                case MirStatement.Assign { Value: MirRvalue.Use { Operand: MirOperand.Move move } } transfer:
                    Assert.True(_held.TryAdd(transfer.Destination.Root.Index, Take(move.Source)), "a live owner is overwritten");
                    break;
                case MirStatement.Assign { Value: MirRvalue.ArrayLength measured }:
                    Access(new Place(measured.Array, new FieldId(0)), isWrite: false);
                    break;
                case MirStatement.Assign { Value: MirRvalue.Borrow borrow } assign:
                    int target = Access(borrow.Place, isWrite: borrow.IsExclusive);
                    Assert.True(_targets.TryAdd(assign.Destination.Root.Index, target), "a bound reference is replaced");
                    break;
                case MirStatement.Assign { Value: MirRvalue.Use use } assign:
                    if (use.Operand is MirOperand.Copy copy)
                    {
                        Access(copy.Place, isWrite: false);
                    }

                    Access(assign.Destination, isWrite: true);
                    break;
                default:
                    Assert.Fail($"unexpected {statement}");
                    break;
            }
        }

        private int Take(LocalId owner)
        {
            Assert.True(_held.Remove(owner.Index, out int instance), $"{owner} owns nothing");
            Assert.Contains(instance, _alive);
            return instance;
        }

        private void Free(int instance)
        {
            _alive.Remove(instance);
            Assert.DoesNotContain(instance, _targets.Values);
        }

        /// <summary>
        /// Checks that the storage exists, that no exclusive reference is bypassed, and that nothing is written while a
        /// shared reference can read it. Returns the storage.
        /// </summary>
        private int Access(Place place, bool isWrite)
        {
            if (place.Index is { } index)
            {
                Access(new Place(index), isWrite: false);
            }

            int storage;
            if (place.IsReferent)
            {
                Assert.True(_targets.TryGetValue(place.Root.Index, out storage), $"{place.Root} is not bound");
            }
            else if (place.IsOwned)
            {
                Assert.True(_held.TryGetValue(place.Root.Index, out storage), $"{place.Root} owns nothing");
            }
            else if (place.Root.Index == Integer)
            {
                storage = 0;
            }
            else
            {
                return -1; // The return value and the condition are never borrowed.
            }

            Assert.True(storage == 0 || _alive.Contains(storage), $"{place} was freed");
            foreach (int other in _targets.Where(t => t.Value == storage && !(place.IsReferent && t.Key == place.Root.Index)).Select(t => t.Key))
            {
                bool isShared = method.Locals[other].Type.Kind == MirTypeKind.SharedReference;
                Assert.True(isShared && !isWrite, $"{(isWrite ? "write to" : "read of")} {place} while {new LocalId(other)} refers to it");
            }

            return storage;
        }
    }
}

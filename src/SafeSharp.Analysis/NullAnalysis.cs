using System.Collections.Immutable;
using SafeSharp.IR;

namespace SafeSharp.Analysis;

/// <summary>
/// Finds uses of owners that can be null, as specified in ADR-0014. Computes which places certainly have an object at
/// every point. A loan excludes every other access to a place, so nothing that this analysis cannot see changes one.
/// </summary>
public static class NullAnalysis
{
    /// <summary>Requires a program in which <see cref="OwnershipAnalysis"/> and <see cref="BorrowAnalysis"/> find no errors.</summary>
    public static ImmutableArray<CompilerDiagnostic> Run(MirProgram program)
    {
        var diagnostics = ImmutableArray.CreateBuilder<CompilerDiagnostic>();
        foreach (var method in program.Methods.Where(m => m.Blocks.Any(UsesNullable)))
        {
            new MethodAnalysis(program, method, diagnostics).Run();
        }

        return diagnostics.ToImmutable();
    }

    private static bool UsesNullable(MirBlock block) =>
        block.Statements.Any(s => s is MirStatement.Assign { Value: MirRvalue.Unwrap } || PlacesOf(s).Any(IsNonNull))
        || PlacesOf(block.Terminator).Any(IsNonNull);

    private static bool IsNonNull(Place place) => place.Path.Any(p => p is MirProjection.NonNull);

    /// <summary>The places that a statement uses, in the order in which it uses them.</summary>
    private static IEnumerable<Place> PlacesOf(MirStatement statement) => statement switch
    {
        MirStatement.Assign assign => PlacesOf(assign.Value).Append(assign.Destination),
        MirStatement.Replace replace => PlacesOf([replace.Value]).Append(replace.Destination),
        MirStatement.Check check => [check.Place],
        MirStatement.Rebind rebind => [rebind.Place],
        MirStatement.Write write => PlacesOf([write.Value]),
        MirStatement.StorageDead or MirStatement.WriteLineEnd => [],
        _ => throw new InvalidOperationException($"Unexpected statement {statement.GetType().Name}."),
    };

    private static IEnumerable<Place> PlacesOf(MirRvalue value) => value switch
    {
        MirRvalue.Use use => PlacesOf([use.Operand]),
        MirRvalue.Unary unary => PlacesOf([unary.Operand]),
        MirRvalue.Binary binary => PlacesOf([binary.Left, binary.Right]),
        MirRvalue.Convert convert => PlacesOf([convert.Operand]),
        MirRvalue.Construct construct => PlacesOf(construct.Fields),
        MirRvalue.AllocateArray allocate => PlacesOf([allocate.Length]),
        MirRvalue.LengthOf length => [length.Place],
        MirRvalue.Borrow borrow => [borrow.Place],
        MirRvalue.Hold hold => [hold.Place],
        MirRvalue.Take take => [take.Place],
        MirRvalue.IsNull test => [test.Place],
        MirRvalue.Wrap or MirRvalue.Unwrap or MirRvalue.ReadInput => [],
        _ => throw new InvalidOperationException($"Unknown rvalue {value.GetType().Name}."),
    };

    private static IEnumerable<Place> PlacesOf(IEnumerable<MirOperand> operands) => operands.OfType<MirOperand.Copy>().Select(c => c.Place);

    private static IEnumerable<Place> PlacesOf(MirTerminator terminator) => terminator switch
    {
        MirTerminator.CondBranch branch => PlacesOf([branch.Condition]),
        MirTerminator.Call { Destination: { } destination } call => PlacesOf(call.Arguments).Append(destination),
        MirTerminator.Call call => PlacesOf(call.Arguments),
        _ => [],
    };

    private sealed class MethodAnalysis(MirProgram program, MirMethod method, ImmutableArray<CompilerDiagnostic>.Builder diagnostics)
    {
        /// <summary>Places of a type that can be null, but that have an object on every path to this point.</summary>
        private ImmutableHashSet<Place> _objects = [];

        /// <summary>The elements of <see cref="_objects"/> by their root.</summary>
        private readonly PlaceIndex _objectsOf = new();
        private bool _isReporting;

        public void Run()
        {
            var atEntry = ForwardAnalysis.Solve(method, _objects, Transfer, Join, Refine);
            _isReporting = true;
            for (int i = 0; i < atEntry.Length; i++)
            {
                Transfer(atEntry[i], method.Blocks[i]);
            }
        }

        /// <summary>The set only gets smaller, so the iteration ends.</summary>
        private static ImmutableHashSet<Place> Join(ImmutableHashSet<Place> target, ImmutableHashSet<Place> incoming) =>
            ReferenceEquals(target, incoming) || target.IsSubsetOf(incoming) ? target : target.Intersect(incoming);

        private ImmutableHashSet<Place> Refine(ImmutableHashSet<Place> atExit, MirBlock block, int successor)
        {
            if (successor != 1 || MirFacts.ComparedWithNull(block) is not { } place)
            {
                return atExit;
            }

            _objectsOf.Add(place.Root, place);
            return atExit.Add(place);
        }

        private ImmutableHashSet<Place> Transfer(ImmutableHashSet<Place> atEntry, MirBlock block)
        {
            _objects = atEntry;
            foreach (var statement in block.Statements)
            {
                Visit(statement);
            }

            if (block.Terminator is MirTerminator.Call call)
            {
                Use(PlacesOf(call), call.Span);
                foreach (var argument in call.Arguments.OfType<MirOperand.Move>())
                {
                    Forget(new Place(argument.Source));
                }

                if (call.Destination is { } destination)
                {
                    Forget(destination);
                }
            }
            else
            {
                Use(PlacesOf(block.Terminator), span: null);
            }

            return _objects;
        }

        private void Visit(MirStatement statement)
        {
            switch (statement)
            {
                case MirStatement.Assign assign:
                    Use(PlacesOf(assign), assign.Span);
                    Visit(assign);
                    break;

                case MirStatement.Replace replace:
                    Use(PlacesOf(replace), replace.Span);
                    if (replace.Value is MirOperand.Move move)
                    {
                        MoveKnowledge(new Place(move.Source), replace.Destination, new Place(move.Source));
                    }
                    else
                    {
                        Forget(replace.Destination);
                    }

                    break;

                case MirStatement.Rebind rebind:
                    Use(PlacesOf(rebind), rebind.Span);
                    MoveKnowledge(rebind.Place, new Place(rebind.Reference).Referent(), new Place(rebind.Reference));
                    break;

                case MirStatement.StorageDead dead:
                    Forget(new Place(dead.Local));
                    break;

                default:
                    Use(PlacesOf(statement), (statement as MirStatement.Check)?.Span);
                    break;
            }
        }

        private void Visit(MirStatement.Assign assign)
        {
            if (MirFacts.Transfer(assign) is { } transfer)
            {
                var source = new Place(transfer.From.Root);
                if (assign.Value is MirRvalue.Unwrap && !_objects.Contains(source))
                {
                    Report("this value can be null, but an object is needed here; compare it with null before", assign.Span);
                }

                MoveKnowledge(transfer.From, transfer.To, source);
                if (assign.Value is MirRvalue.Wrap)
                {
                    Remember(assign.Destination);
                }

                return;
            }

            switch (assign.Value)
            {
                case MirRvalue.Take take:
                    MoveKnowledge(take.Place, assign.Destination, take.Place);
                    break;

                case MirRvalue.Borrow borrow:
                    var referent = assign.Destination.Referent();
                    MoveKnowledge(borrow.Place, borrow.IsWidened ? referent.NonNull() : referent, borrow.IsExclusive ? borrow.Place : null);
                    if (borrow.IsWidened)
                    {
                        Remember(referent);
                    }

                    break;

                default:
                    foreach (var moved in OperandsOf(assign.Value).OfType<MirOperand.Move>())
                    {
                        Forget(new Place(moved.Source));
                    }

                    Forget(assign.Destination);
                    break;
            }
        }

        private static IEnumerable<MirOperand> OperandsOf(MirRvalue value) => value switch
        {
            MirRvalue.Use use => [use.Operand],
            MirRvalue.Construct construct => construct.Fields,
            _ => [],
        };

        /// <summary>What was known about the parts of one place now holds for another one, which has a new value.</summary>
        /// <param name="lost">The place about which nothing is known afterwards, if any.</param>
        private void MoveKnowledge(Place from, Place to, Place? lost)
        {
            Place[] known = [.. KnownWithin(from).Select(p => p.Rebase(from, to))];
            if (lost is { } changed)
            {
                Forget(changed);
            }

            Forget(to);
            foreach (var place in known)
            {
                Remember(place);
            }
        }

        private void Remember(Place place)
        {
            _objectsOf.Add(place.Root, place);
            _objects = _objects.Add(place);
        }

        private void Forget(Place container) => _objects = _objects.Except(KnownWithin(container));

        private IEnumerable<Place> KnownWithin(Place container) => _objects.IsEmpty
            ? []
            : _objectsOf[container.Root].Where(p => p.IsWithin(container) && _objects.Contains(p));

        /// <summary>
        /// Requires an object in every owner on the way to a place. After that there is one, because otherwise the program
        /// has ended.
        /// </summary>
        private void Use(IEnumerable<Place> places, SourceSpan? span)
        {
            foreach (var place in places)
            {
                for (int i = 0; i < place.Path.Length; i++)
                {
                    if (place.Path[i] is not MirProjection.NonNull { IsAsserted: var isAsserted } || place.Prefix(i) is var owner && _objects.Contains(owner))
                    {
                        continue;
                    }

                    if (!isAsserted)
                    {
                        string advice = "compare it with null before";
                        Report(
                            MirFacts.Describe(program, method, owner) is { } name
                                ? $"'{name}' can be null here; {advice}, or let the program fail in that case with '{name}!', which only works before a member or an index and in foreach"
                                : $"this value can be null, but an object is needed here; {advice}",
                            span);
                    }

                    Remember(owner);
                }
            }
        }

        private void Report(string message, SourceSpan? span)
        {
            if (!_isReporting)
            {
                return;
            }

            if (span is null)
            {
                throw new InvalidOperationException($"{method.Name}: {DiagnosticCodes.MayBeNull} without a source location: {message}");
            }

            diagnostics.Add(new CompilerDiagnostic(DiagnosticCodes.MayBeNull, DiagnosticSeverity.Error, message, span));
        }
    }
}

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
        block.Statements.Any(s => s is MirStatement.Assign { Value: MirRvalue.Unwrap } || MirFacts.PlacesOf(s).Any(IsNonNull))
        || MirFacts.PlacesOf(block.Terminator).Any(IsNonNull);

    private static bool IsNonNull(Place place) => place.Path.Any(p => p is MirProjection.NonNull);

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

        /// <summary>Whether a temporary has a share of an element of an array.</summary>
        private bool IsElement(LocalId text) => method.Blocks.SelectMany(b => b.Statements).Any(s =>
            s is MirStatement.Assign { Value: MirRvalue.Share { Place: var place }, Destination: { IsLocal: true, Root: var root } }
                && root == text && place.Path is [.., MirProjection.Index]);

        /// <summary>Whether a reference is only for a call that keeps nothing of it. The source does not always say so, see ADR-0052.</summary>
        private bool IsScopedArgument(LocalId reference) => method.Blocks.Any(b => b.Terminator is MirTerminator.Call call
            && call.Arguments.Select((a, i) => (Argument: a, Index: i)).Any(a => a.Argument is MirOperand.Move { Source: var source } && source == reference
                && program.Methods[call.Callee.Index].Locals[a.Index + 1].IsScoped));

        /// <summary>The set only gets smaller, so the iteration ends.</summary>
        private static ImmutableHashSet<Place> Join(ImmutableHashSet<Place> target, ImmutableHashSet<Place> incoming) =>
            ReferenceEquals(target, incoming) || target.IsSubsetOf(incoming) ? target : target.Intersect(incoming);

        private ImmutableHashSet<Place> Refine(ImmutableHashSet<Place> atExit, MirBlock block, int successor)
        {
            if (MirFacts.HasObject(block, successor) is not { } place)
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
                Use(MirFacts.PlacesOf(call), call.Span);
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
                Use(MirFacts.PlacesOf(block.Terminator), span: null);
            }

            return _objects;
        }

        private void Visit(MirStatement statement)
        {
            switch (statement)
            {
                case MirStatement.Assign assign:
                    Use(MirFacts.PlacesOf(assign), assign.Span, assign.Value is MirRvalue.Borrow ? assign.Destination.Root : null);
                    Visit(assign);
                    break;

                case MirStatement.Replace replace:
                    Use(MirFacts.PlacesOf(replace), replace.Span);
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
                    Use(MirFacts.PlacesOf(rebind), rebind.Span);
                    MoveKnowledge(rebind.Place, new Place(rebind.Reference).Referent(), new Place(rebind.Reference));
                    break;

                case MirStatement.Split split:
                    Use(MirFacts.PlacesOf(split), split.Span);
                    Forget(split.Source);
                    Forget(new Place(split.First));
                    Forget(new Place(split.Second));
                    break;

                case MirStatement.StorageDead dead:
                    Forget(new Place(dead.Local));
                    break;

                default:
                    Use(MirFacts.PlacesOf(statement), (statement as MirStatement.Check)?.Span);
                    break;
            }
        }

        private void Visit(MirStatement.Assign assign)
        {
            if (MirFacts.Transfer(assign) is { } transfer)
            {
                var source = new Place(transfer.From.Root);
                if (assign.Value is MirRvalue.Unwrap { IsTrusted: false } && !_objects.Contains(source))
                {
                    Report(
                        method.Locals[source.Root.Index].Type.IsText
                            ? IsElement(source.Root)
                                ? "this element can be null, but a string is needed here, and a comparison proves nothing about an element; compare a variable that has it, or give another string for null with '??'"
                                : "this value can be null, but a string is needed here; compare it with null before, or give another string for null with '??'"
                            : method.Locals[source.Root.Index].Type.IsSharedObject && IsElement(source.Root)
                                ? "this element can be null, but an object is needed here, and a comparison proves nothing about an element; compare a variable that has it"
                            : "this value can be null, but an object is needed here; compare it with null before; '!' only works before a member or an index and in foreach",
                        assign.Span);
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
                case MirRvalue.Upcast upcast:
                    MoveObject(new Place(upcast.Source), assign.Destination, isLost: true);
                    break;

                case MirRvalue.Borrow { Interface: not null } borrow:
                    MoveObject(borrow.Place, assign.Destination.Referent(), borrow.IsExclusive);
                    if (borrow.IsWidened)
                    {
                        Remember(assign.Destination.Referent());
                    }

                    break;

                case MirRvalue.Take take:
                    MoveKnowledge(take.Place, assign.Destination, take.Place);
                    break;

                case MirRvalue.Share share:
                    MoveKnowledge(share.Place, assign.Destination, lost: null);
                    break;

                case MirRvalue.Borrow borrow:
                    var referent = assign.Destination.Referent();
                    MoveKnowledge(borrow.Place, borrow.IsWidened ? referent.NonNull() : referent, borrow.IsExclusive ? borrow.Place : null);
                    if (borrow.IsWidened)
                    {
                        Remember(referent);
                    }

                    break;

                case MirRvalue.BorrowRange { IsExclusive: true } range:
                    Forget(range.Source); // Of its elements. That there is an array is known about the place of its owner.
                    Forget(assign.Destination);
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

        /// <summary>
        /// Like <see cref="MoveKnowledge"/> for an object that gets behind an interface: only whether there is one stays known,
        /// because the parts of an object are only seen with its class.
        /// </summary>
        private void MoveObject(Place from, Place to, bool isLost)
        {
            bool isObject = _objects.Contains(from);
            if (isLost)
            {
                Forget(from);
            }

            Forget(to);
            if (isObject)
            {
                Remember(to);
            }
        }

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
        /// <param name="reference">The local that gets a reference to the place, if any.</param>
        private void Use(IEnumerable<Place> places, SourceSpan? span, LocalId? reference = null)
        {
            foreach (var place in places)
            {
                for (int i = 0; i < place.Path.Length; i++)
                {
                    if (place.Path[i] is not MirProjection.NonNull { IsAsserted: var isAsserted, IsReferenced: var isReferenced, IsTrusted: var isTrusted }
                        || place.Prefix(i) is var owner && _objects.Contains(owner))
                    {
                        continue;
                    }

                    if (!isAsserted && !isTrusted)
                    {
                        Report(Explain(owner, isReferenced, reference is { } borrowed && IsScopedArgument(borrowed)), span);
                    }

                    Remember(owner);
                }
            }
        }

        /// <summary>
        /// Why an owner needs an object here, and what helps. A comparison with null proves nothing about an element,
        /// because every access evaluates its index again, see ADR-0026.
        /// </summary>
        /// <param name="isReferenced">Whether a reference of a type without '?' refers to the object.</param>
        /// <param name="isLent">Whether that reference is only for a call.</param>
        private string Explain(Place owner, bool isReferenced, bool isLent)
        {
            string? name = MirFacts.Describe(program, method, owner);
            bool isElement = owner.Path.Any(p => p is MirProjection.Index);
            string what = name is null ? (isElement ? "this element" : "this value") : $"'{name}'";
            string fail = $"let the program fail in that case with '{name}!', which only works before a member or an index and in foreach";
            return (isReferenced, isElement, name) switch
            {
                (true, true, _) when isLent => $"{what} can be null here, and the method that borrows it does not check that, also not with '!'; "
                    + "first let 'ref readonly var x = ref ...' refer to it, and compare 'x' with null before the call",
                (true, false, _) when isLent => $"{what} can be null here, and the method that borrows it does not check that, also not with '!'; "
                    + $"{(name is null ? "put it into a variable and compare that" : "compare it")} with null before the call",
                (true, _, _) => $"{what} can be null here, and C# does not check for null when it takes a reference, also not with '!'; "
                    + $"{(isElement || name is null ? "" : "compare it with null before, or ")}give the reference a type with '?'",
                (_, true, { }) => $"{what} can be null here, and a comparison with null proves nothing about an element; {fail}",
                (_, true, null) => $"{what} can be null here, and a comparison with null proves nothing about an element; let the program fail in that case with '!', which only works before a member or an index and in foreach",
                (_, false, { }) => $"{what} can be null here; compare it with null before, or {fail}",

                // A value without a name is a new one each time, such as the result of a call.
                (_, false, null) => "this value can be null here; let the program fail in that case with '!', which only works before a member or an index and in foreach",
            };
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

            diagnostics.Add(new CompilerDiagnostic(DiagnosticCodes.MayBeNull, DiagnosticSeverity.Error, message, span) { Method = method.Id });
        }
    }
}

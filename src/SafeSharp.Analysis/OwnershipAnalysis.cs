using System.Collections.Immutable;
using SafeSharp.IR;

namespace SafeSharp.Analysis;

/// <param name="Program">The program with explicit drops, or null if there are errors.</param>
public sealed record OwnershipResult(MirProgram? Program, ImmutableArray<CompilerDiagnostic> Diagnostics);

/// <summary>
/// Move checking and drop elaboration, as specified in ADR-0005. Computes which locals own an object at every point,
/// reports uses of moved owners, and makes every free explicit. It also reports string fields that a constructor reads
/// before it assigns them, because these would be null.
/// <para>
/// Moving an owner out of a part of an object leaves null there, see ADR-0014, so nothing more has to be freed. But C#
/// leaves the reference, so the analysis also reports every use that could see the difference.
/// </para>
/// <para>
/// A struct with an object moves as the object does, see ADR-0030. A part can leave it, also a part that is such a struct. The
/// rest of it stays live and is dropped as a whole, because what left is null or zero.
/// </para>
/// </summary>
public static class OwnershipAnalysis
{
    /// <summary>Requires a program accepted by <see cref="MirVerifier.CheckLowered"/>.</summary>
    public static OwnershipResult Run(MirProgram program)
    {
        var diagnostics = ImmutableArray.CreateBuilder<CompilerDiagnostic>();
        var shares = new SharedValues(program.Classes);
        var methods = program.Methods
            .Select(m => m.Locals.Any(l => shares.IsReleased(l.Type) || l.Type.IsLoan) ? new MethodAnalysis(program, shares, m, diagnostics).Run() : m)
            .ToImmutableArray();
        return diagnostics.Count > 0
            ? new OwnershipResult(null, diagnostics.ToImmutable())
            : new OwnershipResult(program with { Methods = methods }, []);
    }

    /// <summary>What is known about one owner or string. The default value means that it never had a value on any path.</summary>
    /// <param name="Live">Owns an object, has a share of a string, or is a struct with these, on every path.</param>
    /// <param name="Partial">Not live, but live on some path into an earlier join.</param>
    /// <param name="MovedAt">The first move in source order that can reach this point.</param>
    /// <param name="Opened">For a resource that is live on some path: the first assignment that can have stored it.</param>
    private readonly record struct OwnerState(bool Live, bool Partial = false, SourceSpan? MovedAt = null, SourceSpan? Opened = null)
    {
        public static OwnerState Join(OwnerState a, OwnerState b) => a.Live && b.Live
            ? a with { Opened = First(a.Opened, b.Opened) }
            : new OwnerState(Live: false, a.Live || b.Live || a.Partial || b.Partial, First(a.MovedAt, b.MovedAt));
    }

    private static SourceSpan? First(SourceSpan? a, SourceSpan? b) =>
        a is null || (b is not null && (b.StartLine, b.StartColumn).CompareTo((a.StartLine, a.StartColumn)) < 0) ? b : a;

    /// <summary>How messages name a place that C# has no name for: behind what a call lends or returns, or in a new object.</summary>
    private static string Unnamed(MirType root, Place place)
    {
        if (!root.IsReference)
        {
            return $"a part of a new {(root.IsOwner ? "object" : "struct")}";
        }

        string whole = root.IsLent ? "a lent object" : $"the {(root.Referent.IsOwner ? "object" : "struct")} that the call returns by reference";
        return place.Path.Any(p => p is MirProjection.Field or MirProjection.Index) ? $"a part of {whole}" : whole;
    }

    /// <summary>A part of an object or struct from which the owner or struct was moved, and which has not been assigned since.</summary>
    /// <param name="Name">How messages name the part: as C# writes it, in quotes, or a description.</param>
    /// <param name="Type">The type of the value that was moved.</param>
    /// <param name="Partial">Whether this is only so on some path.</param>
    /// <param name="Holder">
    /// The local that has the moved value now, if there is only one. If it turns out to be null, then C# also has null in
    /// the part. Null for a struct, which never is.
    /// </param>
    private sealed record MovedPart(string Name, MirType Type, SourceSpan MovedAt, bool Partial = false, LocalId? Holder = null)
    {
        public static MovedPart Join(MovedPart a, MovedPart b)
        {
            var first = ReferenceEquals(First(a.MovedAt, b.MovedAt), a.MovedAt) ? a : b;
            return first with { Partial = a.Partial || b.Partial, Holder = a.Holder == b.Holder ? a.Holder : null };
        }
    }

    /// <param name="Owners">By local index; locals in the default state are absent, which keeps the many temporaries out.</param>
    /// <param name="Parts">The places from which owners were moved.</param>
    private sealed record State(ImmutableSortedDictionary<int, OwnerState> Owners, ImmutableDictionary<Place, MovedPart> Parts);

    private sealed class MethodAnalysis(MirProgram program, SharedValues shares, MirMethod method, ImmutableArray<CompilerDiagnostic>.Builder diagnostics)
    {
        private static readonly ImmutableSortedDictionary<int, OwnerState> Empty = ImmutableSortedDictionary<int, OwnerState>.Empty;

        /// <inheritdoc cref="State.Owners"/>
        private ImmutableSortedDictionary<int, OwnerState> _state = Empty;

        /// <inheritdoc cref="State.Parts"/>
        private ImmutableDictionary<Place, MovedPart> _parts = ImmutableDictionary<Place, MovedPart>.Empty;

        /// <summary>The keys of <see cref="_parts"/> by their root, and by the local that can be their holder.</summary>
        private readonly PlaceIndex _partsOf = new();
        private readonly PlaceIndex _partsHeldBy = new();

        /// <summary>The moves out of references that were reported, because several ways out of a method can miss one value.</summary>
        private readonly HashSet<SourceSpan> _reportedMoves = [];

        /// <summary>Where the resources that were reported came from.</summary>
        private readonly HashSet<SourceSpan> _reportedOpen = [];

        /// <summary>Receives the elaborated statements. Null while iterating, when nothing is reported either.</summary>
        private List<MirStatement>? _output;

        public MirMethod Run()
        {
            // A join can only make an owner less live, more partial or moved earlier, and the same holds for parts. So the
            // iteration ends.
            var parameters = Empty.AddRange(Enumerable.Range(1, method.ParameterCount)
                .Where(i => shares.IsReleased(method.Locals[i].Type))
                .Select(i => KeyValuePair.Create(i, new OwnerState(Live: true))));
            var atEntry = ForwardAnalysis.Solve(method, new State(parameters, _parts), Transfer, Join, Refine);

            var blocks = new List<MirBlock>(method.Blocks);
            for (int i = 0; i < method.Blocks.Length; i++)
            {
                _output = [];
                Transfer(atEntry[i], method.Blocks[i]);
                var terminator = DropOnEdges(method.Blocks[i].Terminator, atEntry, blocks);
                blocks[i] = new MirBlock([.. _output], terminator);
            }

            return method with { Blocks = [.. blocks] };
        }

        private State Transfer(State atEntry, MirBlock block)
        {
            (_state, _parts) = atEntry;
            Visit(block);
            return new State(_state, _parts);
        }

        /// <summary>If a moved value is null, then so is the place that it comes from, also in C#.</summary>
        private State Refine(State atExit, MirBlock block, int successor)
        {
            if (successor != 0 || atExit.Parts.IsEmpty || MirFacts.ComparedWithNull(block) is not { IsLocal: true, Root: var tested })
            {
                return atExit;
            }

            return atExit with { Parts = atExit.Parts.RemoveRange(HeldBy(tested, atExit.Parts)) };
        }

        /// <summary>Returns <paramref name="target"/> itself if nothing changes.</summary>
        private static State Join(State target, State incoming)
        {
            var owners = Join(target.Owners, incoming.Owners);
            var parts = Join(target.Parts, incoming.Parts);
            return ReferenceEquals(owners, target.Owners) && ReferenceEquals(parts, target.Parts) ? target : new State(owners, parts);
        }

        private static ImmutableDictionary<Place, MovedPart> Join(
            ImmutableDictionary<Place, MovedPart> target,
            ImmutableDictionary<Place, MovedPart> incoming)
        {
            if (ReferenceEquals(target, incoming))
            {
                return target;
            }

            var result = target;
            foreach (var (place, part) in target)
            {
                var joined = incoming.TryGetValue(place, out var other) ? MovedPart.Join(part, other) : part with { Partial = true };
                if (joined != part)
                {
                    result = result.SetItem(place, joined);
                }
            }

            foreach (var (place, part) in incoming)
            {
                if (!target.ContainsKey(place))
                {
                    result = result.Add(place, part with { Partial = true });
                }
            }

            return result;
        }

        /// <summary>Returns <paramref name="target"/> itself if nothing changes.</summary>
        private static ImmutableSortedDictionary<int, OwnerState> Join(
            ImmutableSortedDictionary<int, OwnerState> target,
            ImmutableSortedDictionary<int, OwnerState> incoming)
        {
            if (ReferenceEquals(target, incoming))
            {
                return target;
            }

            var result = target;
            foreach (var (local, state) in target)
            {
                var joined = OwnerState.Join(state, incoming.GetValueOrDefault(local));
                if (joined != state)
                {
                    result = result.SetItem(local, joined);
                }
            }

            foreach (var (local, state) in incoming)
            {
                if (!target.ContainsKey(local))
                {
                    result = result.SetItem(local, OwnerState.Join(default, state));
                }
            }

            return result;
        }

        /// <summary>
        /// An owner that is live here but not at the start of the successor was moved or never assigned on another path.
        /// It cannot be used after the join, so its object is freed on this edge.
        /// </summary>
        private MirTerminator DropOnEdges(
            MirTerminator terminator,
            State[] atEntry,
            List<MirBlock> blocks)
        {
            MirStatement[] DropsFor(BlockId successor)
            {
                if (ReferenceEquals(_state, atEntry[successor.Index].Owners))
                {
                    return [];
                }

                LocalId[] dropped =
                [
                    .. _state
                        .Where(s => s.Value.Live && shares.IsReleased(method.Locals[s.Key].Type) && !atEntry[successor.Index].Owners.GetValueOrDefault(s.Key).Live)
                        .Reverse()
                        .Select(s => new LocalId(s.Key)),
                ];
                foreach (var owner in dropped)
                {
                    RequireNoResource(owner);
                }

                return [.. dropped.Select(d => new MirStatement.Drop(d))];
            }

            BlockId Redirect(BlockId successor)
            {
                var drops = DropsFor(successor);
                if (drops.Length == 0)
                {
                    return successor;
                }

                blocks.Add(new MirBlock([.. drops], new MirTerminator.Goto(successor)));
                return new BlockId(blocks.Count - 1);
            }

            switch (terminator)
            {
                case MirTerminator.Goto jump:
                    _output!.AddRange(DropsFor(jump.Target));
                    return jump;
                case MirTerminator.CondBranch branch:
                    return branch with { IfTrue = Redirect(branch.IfTrue), IfFalse = Redirect(branch.IfFalse) };
                case MirTerminator.Call call:
                    return call with { Next = Redirect(call.Next) };
                case MirTerminator.Return or MirTerminator.Fail:
                    return terminator;
                default:
                    throw new InvalidOperationException($"Unknown terminator {terminator.GetType().Name}.");
            }
        }

        private void Visit(MirBlock block)
        {
            foreach (var statement in block.Statements)
            {
                switch (statement)
                {
                    case MirStatement.Assign assign:
                        Visit(assign);
                        _output?.Add(assign);
                        break;

                    case MirStatement.Replace replace:
                        Visit(replace.Value, replace.Span);
                        Write(replace.Destination, replace.Span);
                        var stored = replace.Value switch
                        {
                            MirOperand.Move move => method.Locals[move.Source.Index].Type,
                            MirOperand.ConstNull none => none.Type, // The one that was there is lost all the same.
                            _ => null,
                        };
                        if (_output is not null && stored is not null && shares.IsResource(stored))
                        {
                            ReportOpen(replace.Span, "is stored where another one can be, which the program would no longer close; return it instead");
                        }

                        _output?.Add(replace);
                        break;

                    case MirStatement.Check check:
                        CheckUse(check.Place, check.Span);
                        _output?.Add(check);
                        break;

                    case MirStatement.Rebind rebind:
                        CheckWholeUse(rebind.Place, rebind.Span);
                        EndReference(rebind.Reference);
                        _output?.Add(rebind);
                        break;

                    case MirStatement.Split split:
                        Visit(split.Position, split.Span);
                        CheckWholeUse(split.Source, split.Span);
                        _output?.Add(split);
                        break;

                    case MirStatement.Write or MirStatement.WriteLineEnd:
                        _output?.Add(statement); // Reads a value that always exists, and moves nothing.
                        break;

                    case MirStatement.StorageDead dead when method.Locals[dead.Local.Index].Type.IsLoan:
                        EndReference(dead.Local);
                        _output?.Add(dead);
                        break;

                    case MirStatement.Close close:
                        if (_state.GetValueOrDefault(close.Owner.Index) is { Live: false, MovedAt: { } moved } && _output is not null)
                        {
                            ReportGivenAway(close.Owner, moved);
                        }
                        else
                        {
                            Move(close.Owner, close.Span);
                        }

                        _output?.Add(close);
                        break;

                    case MirStatement.StorageDead dead:
                        if (_state.GetValueOrDefault(dead.Local.Index).Live)
                        {
                            RequireNoResource(dead.Local);
                            _output?.Add(new MirStatement.Drop(dead.Local));
                        }

                        _state = _state.Remove(dead.Local.Index);
                        ForgetParts(new Place(dead.Local));
                        ForgetHolder(dead.Local);
                        break;

                    default:
                        throw new InvalidOperationException($"Unexpected statement {statement.GetType().Name}.");
                }
            }

            switch (block.Terminator)
            {
                case MirTerminator.CondBranch branch:
                    Visit(branch.Condition, span: null);
                    break;

                case MirTerminator.Call call:
                    foreach (var argument in call.Arguments)
                    {
                        Visit(argument, call.Span);
                    }

                    if (call.Destination is { } destination)
                    {
                        Write(destination, call.Span);
                    }

                    break;

                case MirTerminator.Return when shares.IsReleased(method.ReturnType):
                    Move(LocalId.Return, span: null);
                    break;
            }
        }

        private void Visit(MirStatement.Assign assign)
        {
            // A value that only moves to another local still says whether its original place is null in C#.
            var held = assign is { Destination.IsLocal: true, Value: MirRvalue.Upcast { Source: var hidden } } ? HeldBy(hidden, _parts)
                : MirFacts.Transfer(assign) is { } transfer ? HeldBy(transfer.From.Root, _parts) : [];
            Visit(assign.Value, assign.Span);
            Write(assign.Destination, assign.Span);
            foreach (var place in held)
            {
                if (_parts.TryGetValue(place, out var part))
                {
                    Record(place, part with { Holder = assign.Destination.Root });
                }
            }

            if (assign is { Value: MirRvalue.Take take, Span: { } span })
            {
                string name = MirFacts.Describe(program, method, take.Place) is { } described ? $"'{described}'" : Unnamed(method.Locals[take.Place.Root.Index].Type, take.Place);
                var type = method.Locals[assign.Destination.Root.Index].Type;
                ForgetParts(take.Place);
                Record(take.Place, new MovedPart(name, type, span, Holder: type.IsNullable ? assign.Destination.Root : null));
            }
        }

        private void Record(Place place, MovedPart part)
        {
            _partsOf.Add(place.Root, place);
            if (part.Holder is { } holder)
            {
                _partsHeldBy.Add(holder, place);
            }

            _parts = _parts.SetItem(place, part);
        }

        private Place[] HeldBy(LocalId local, ImmutableDictionary<Place, MovedPart> parts) => parts.IsEmpty
            ? []
            : [.. _partsHeldBy[local].Where(p => parts.TryGetValue(p, out var part) && part.Holder == local)];

        /// <summary>The moved parts of a local, in source order.</summary>
        private IEnumerable<KeyValuePair<Place, MovedPart>> PartsOf(LocalId local) => _parts.IsEmpty
            ? []
            : _partsOf[local]
                .Where(_parts.ContainsKey)
                .Select(p => KeyValuePair.Create(p, _parts[p]))
                .OrderBy(p => (p.Value.MovedAt.StartLine, p.Value.MovedAt.StartColumn));

        private void Visit(MirRvalue value, SourceSpan? span)
        {
            switch (value)
            {
                case MirRvalue.Use use:
                    Visit(use.Operand, span);
                    break;
                case MirRvalue.Unary unary:
                    Visit(unary.Operand, span);
                    break;
                case MirRvalue.Binary binary:
                    Visit(binary.Left, span);
                    Visit(binary.Right, span);
                    break;
                case MirRvalue.Convert convert:
                    Visit(convert.Operand, span);
                    break;
                case MirRvalue.Construct construct:
                    foreach (var field in construct.Fields)
                    {
                        Visit(field, span);
                    }

                    break;
                case MirRvalue.NewArray array:
                    foreach (var element in array.Elements)
                    {
                        Visit(element, span);
                    }

                    break;
                case MirRvalue.AllocateArray allocate:
                    Visit(allocate.Length, span);
                    break;
                case MirRvalue.Share share:
                    CheckUse(share.Place, span);
                    break;
                case MirRvalue.Join join:
                    foreach (var piece in join.Pieces)
                    {
                        if (piece.Characters is { } place)
                        {
                            CheckUse(place, span);
                        }

                        foreach (var operand in piece.Operands)
                        {
                            Visit(operand, span);
                        }
                    }

                    break;
                case MirRvalue.Repeat repeat:
                    Visit(repeat.Character, span);
                    Visit(repeat.Count, span);
                    break;
                case MirRvalue.LengthOf length:
                    CheckUse(length.Place, span);
                    break;
                case MirRvalue.IsNull test:
                    CheckUse(test.Place, span);
                    break;
                case MirRvalue.Hold hold:
                    CheckUse(hold.Place, span);
                    break;
                case MirRvalue.Borrow borrow:
                    CheckWholeUse(borrow.Place, span);
                    if (borrow is { IsExclusive: true, Place.IsLocal: true })
                    {
                        ForgetHolder(borrow.Place.Root); // Something else can be stored in it.
                    }

                    break;
                case MirRvalue.BorrowRange range:
                    foreach (var bound in range.Bounds)
                    {
                        Visit(bound, span);
                    }

                    CheckWholeUse(range.Source, span);
                    break;
                case MirRvalue.Take take:
                    CheckWholeUse(take.Place, span);
                    break;
                case MirRvalue.IsClass test:
                    CheckUse(test.Place, span);
                    break;
                case MirRvalue.Upcast upcast:
                    Move(upcast.Source, span);
                    break;
                case MirRvalue.Downcast downcast:
                    Move(downcast.Source, span);
                    break;
                case MirRvalue.Wrap wrap:
                    Move(wrap.Source, span);
                    break;
                case MirRvalue.Unwrap unwrap:
                    Move(unwrap.Source, span);
                    break;
                case MirRvalue.SystemCall call:
                    foreach (var argument in call.Arguments)
                    {
                        Visit(argument, span);
                    }

                    break;
                case MirRvalue.OpenFile open:
                    CheckUse(open.Path, span);
                    break;
                case MirRvalue.Transfer transfer:
                    Visit(transfer.Handle, span);
                    Visit(transfer.Start, span);
                    Visit(transfer.Count, span);
                    CheckUse(transfer.Buffer, span);
                    break;
                case MirRvalue.ReadInput or MirRvalue.RandomSeed or MirRvalue.LendNull or MirRvalue.ConstSlice:
                    break;
                default:
                    throw new InvalidOperationException($"Unknown rvalue {value.GetType().Name}.");
            }
        }

        private void Visit(MirOperand operand, SourceSpan? span)
        {
            switch (operand)
            {
                case MirOperand.Move move when shares.IsReleased(method.Locals[move.Source.Index].Type):
                    Move(move.Source, span);
                    break;
                case MirOperand.Move move:
                    CheckWholeUse(new Place(move.Source).Referent(), span);
                    ForgetParts(new Place(move.Source));
                    break;
                case MirOperand.Copy copy:
                    CheckUse(copy.Place, span);
                    break;
            }
        }

        private void Move(LocalId source, SourceSpan? span)
        {
            CheckWholeUse(new Place(source), span);
            ForgetHolder(source);
            ForgetParts(new Place(source));

            // Only variables can be named again. Forgetting temporaries keeps the state small.
            _state = IsVariable(source)
                ? _state.SetItem(source.Index, new OwnerState(Live: false, MovedAt: span))
                : _state.Remove(source.Index);
        }

        private void Write(Place destination, SourceSpan? span)
        {
            var root = destination.Root;
            ForgetParts(destination);
            if (!destination.IsLocal)
            {
                CheckUse(destination, span);
            }
            else if (shares.IsReleased(method.Locals[root.Index].Type))
            {
                // The value was already evaluated, so nothing needs the previous object any more.
                if (_state.GetValueOrDefault(root.Index).Live)
                {
                    RequireNoResource(root);
                    _output?.Add(new MirStatement.Drop(root));
                }

                _state = _state.SetItem(root.Index, new OwnerState(Live: true, Opened: shares.IsResource(method.Locals[root.Index].Type) ? span : null));
                ForgetHolder(root);
            }
        }

        /// <summary>Where this analysis would free the object of a local. It never does so with a resource, see ADR-0036.</summary>
        private void RequireNoResource(LocalId owner)
        {
            if (_output is not null && shares.IsResource(method.Locals[owner.Index].Type))
            {
                ReportOpen(_state[owner.Index].Opened, "is not closed on every path; declare a variable for it with 'using var', or return it");
            }
        }

        /// <summary>Reports each resource once, because several ways out of a method can miss it.</summary>
        private void ReportOpen(SourceSpan? opened, string problem)
        {
            if (opened is null || _reportedOpen.Add(opened))
            {
                Report(DiagnosticCodes.OpenResource, $"the resource {problem}", opened);
            }
        }

        private void ForgetParts(Place container)
        {
            if (!_parts.IsEmpty)
            {
                _parts = _parts.RemoveRange(_partsOf[container.Root].Where(p => p.IsWithin(container)));
            }
        }

        /// <summary>The local no longer has the value that it got from some part.</summary>
        private void ForgetHolder(LocalId local)
        {
            foreach (var place in HeldBy(local, _parts))
            {
                _parts = _parts.SetItem(place, _parts[place] with { Holder = null });
            }
        }

        /// <summary>
        /// Nothing refers to the place through this reference any more. Whoever can use it next must find what C# has there.
        /// </summary>
        private void EndReference(LocalId reference)
        {
            foreach (var (_, part) in PartsOf(reference))
            {
                if (_output is not null && _reportedMoves.Add(part.MovedAt))
                {
                    string end = method.Locals[reference.Index] switch
                    {
                        { Kind: MirLocalKind.Parameter } => "before the method returns, on every path",
                        { Name: { } name } => $"while '{name}' refers to it, on every path",
                        { Type.IsLent: true } => "through the same lent object, on every path; store that object in a variable first",
                        _ => "while the reference that the call returned refers to it, on every path",
                    };
                    Report(
                        DiagnosticCodes.MoveOutOfBorrow,
                        $"{part.Name} is moved here, so it must be assigned again {end}",
                        part.MovedAt,
                        part.MovedAt);
                }
            }

            ForgetParts(new Place(reference));
        }

        /// <summary>For uses that can see every part of the place, such as moving or borrowing it.</summary>
        private void CheckWholeUse(Place place, SourceSpan? span)
        {
            CheckUse(place, span);
            if (_output is not null && PartsOf(place.Root).FirstOrDefault(p => p.Key != place && p.Key.IsWithin(place)).Value is { } part)
            {
                string whole = MirFacts.TypeOf(program, method, place).Kind == MirTypeKind.Struct ? "struct" : "object";
                Report(
                    part.Partial ? DiagnosticCodes.MaybeMoved : DiagnosticCodes.UseAfterMove,
                    $"the {whole} {(part.Partial ? "can be" : "is")} incomplete here; {part.Name} was moved at line {part.MovedAt.StartLine}, column {part.MovedAt.StartColumn} and must be assigned again before",
                    span,
                    part.MovedAt);
            }
        }

        private void CheckUse(Place place, SourceSpan? span)
        {
            var owner = place.Root;
            if (_output is null)
            {
                return;
            }

            foreach (var (_, part) in PartsOf(owner).Where(p => place.IsWithin(p.Key)))
            {
                ReportMoved(part.Name, part.Type, part.MovedAt, part.Partial, span);
            }

            if (!shares.IsReleased(method.Locals[owner.Index].Type))
            {
                return;
            }

            var state = _state.GetValueOrDefault(owner.Index);
            if (state.Live)
            {
                return;
            }

            string name = method.Locals[owner.Index].Name ?? owner.ToString();
            if (state.MovedAt is not { } at)
            {
                // The official compiler reports this for locals, but only warns about fields. It also allows a lambda to assign a local first.
                string when = state.Partial ? "on every path" : "yet";
                Report(DiagnosticCodes.UnassignedField, $"'{name}' has not been assigned {when}", IsVariable(owner) ? span : null);
                return;
            }

            if (IsClosedAt(owner, span))
            {
                ReportGivenAway(owner, at);
                return;
            }

            ReportMoved($"'{name}'", method.Locals[owner.Index].Type, at, state.Partial, IsVariable(owner) ? span : null);
        }

        /// <summary>
        /// Whether <c>using</c> closes a variable that it declares there. The call of a <c>Dispose</c> of the program comes before that and has
        /// the same place, see ADR-0058.
        /// </summary>
        private bool IsClosedAt(LocalId owner, SourceSpan? span) =>
            span is not null && method.Blocks.Any(b => b.Statements.Any(s => s is MirStatement.Close close && close.Owner == owner && close.Span == span));

        private void ReportGivenAway(LocalId owner, SourceSpan moved)
        {
            if (_reportedMoves.Add(moved))
            {
                string name = method.Locals[owner.Index].Name ?? $"{owner}";
                Report(DiagnosticCodes.UseAfterMove, $"'{name}' gives its object away, but 'using' closes it at the end of the block; declare the variable without 'using' to give it away", moved, moved);
            }
        }

        private void ReportMoved(string name, MirType type, SourceSpan at, bool isPartial, SourceSpan? span)
        {
            var owner = type.IsNullable ? type.Element! : type;
            bool isStruct = shares.IsMovedStruct(type);
            string move = $"moved at line {at.StartLine}, column {at.StartColumn}"
                + (owner.Kind == MirTypeKind.Owner && program.Classes[owner.Class.Index].TypeParameter is { } parameter
                    ? $"; '{parameter}' can stand for a class, so its values are moved; to copy them, declare 'where {parameter} : unmanaged'"
                    : isStruct ? "; a value with an object or array is moved, not copied" : "");
            if (isPartial)
            {
                Report(DiagnosticCodes.MaybeMoved, $"{name} may not {(isStruct ? "have a value" : "own an object")} here; it can be {move}", span, at);
            }
            else
            {
                Report(DiagnosticCodes.UseAfterMove, $"{name} no longer {(isStruct ? "has a value" : "owns an object")}; it was {move}", span, at);
            }
        }

        private bool IsVariable(LocalId local) =>
            method.Locals[local.Index].Kind is MirLocalKind.Parameter or MirLocalKind.User;

        private void Report(string code, string message, SourceSpan? span, SourceSpan? movedAt = null)
        {
            if (span is null)
            {
                throw new InvalidOperationException($"{method.Name}: {code} without a source location: {message}");
            }

            diagnostics.Add(new CompilerDiagnostic(code, DiagnosticSeverity.Error, message, span) { Method = method.Id, MovedAt = movedAt });
        }
    }
}

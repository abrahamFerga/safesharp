using System.Collections.Immutable;
using SafeSharp.IR;

namespace SafeSharp.Analysis;

/// <summary>
/// Borrow checking, as specified in ADR-0009 and ADR-0025. Computes which loans are active at every point and reports
/// every access to a borrowed place that its loans do not permit.
/// </summary>
public static class BorrowAnalysis
{
    /// <summary>
    /// Requires a program accepted by <see cref="MirVerifier.CheckLowered"/>, in which <see cref="ReferenceLiveness"/>
    /// has marked the ends of the references.
    /// </summary>
    public static ImmutableArray<CompilerDiagnostic> Run(MirProgram program)
    {
        var diagnostics = ImmutableArray.CreateBuilder<CompilerDiagnostic>();
        foreach (var method in program.Methods)
        {
            var analysis = new MethodAnalysis(program, method, diagnostics);
            if (analysis.HasLoans)
            {
                analysis.Run();
            }
        }

        return diagnostics.ToImmutable();
    }

    /// <summary>
    /// A loan that a reference holds. The order groups the loans of one variable and puts exclusive ones first.
    /// </summary>
    /// <param name="Holder">The local that keeps the loan active.</param>
    /// <param name="Origin">
    /// The local that the loan was made for. References that are derived from it hold the loan as well.
    /// </param>
    /// <param name="Hold">For a loan that only keeps an owner in its place. It is also shared.</param>
    private sealed record Loan(Place Place, bool IsShared, LocalId Holder, LocalId Origin, SourceSpan? Span = null, MirRvalue.Hold? Hold = null)
        : IComparable<Loan>
    {
        /// <summary>
        /// Several statements can bind a span, so its loans can differ only in their places or in where they start, see ADR-0050.
        /// </summary>
        public int CompareTo(Loan? other)
        {
            if (other is null)
            {
                return 1;
            }

            int order = (Place.Root.Index, IsShared, Holder.Index, Origin.Index, Place.Path.Length)
                .CompareTo((other.Place.Root.Index, other.IsShared, other.Holder.Index, other.Origin.Index, other.Place.Path.Length));
            for (int i = 0; order == 0 && i < Place.Path.Length; i++)
            {
                order = OrderOf(Place.Path[i]).CompareTo(OrderOf(other.Place.Path[i]));
            }

            return order != 0 ? order : PositionOf(Span).CompareTo(PositionOf(other.Span));
        }

        private static (int, int) OrderOf(MirProjection projection) => projection switch
        {
            MirProjection.Referent => (0, 0),
            MirProjection.Field field => (1, field.Id.Index),
            MirProjection.Index index => (2, index.Local.Index),
            MirProjection.NonNull => (3, 0),
            MirProjection.As known => (4, known.Class.Index),
            _ => throw new InvalidOperationException($"Unknown projection {projection}."),
        };

        private static (int, int, int, int) PositionOf(SourceSpan? span) =>
            span is null ? default : (span.StartLine, span.StartColumn, span.EndLine, span.EndColumn);

        /// <summary>
        /// Whether the two places can share memory. Different fields of the same object cannot, whatever comes after them.
        /// Different indexes can be equal. If the loan only keeps an owner in its place, the memory is that of the owner.
        /// </summary>
        public bool Overlaps(Place other) => Place.Root == other.Root
            && (Hold is null || Hold.Forbids(other))
            && !Place.Path.Zip(other.Path).Any(p => p is (MirProjection.Field first, MirProjection.Field second) && first != second);
    }

    private sealed class MethodAnalysis
    {
        private readonly MirProgram _program;
        private readonly MirMethod _method;
        private readonly ImmutableArray<CompilerDiagnostic>.Builder _diagnostics;

        private ImmutableSortedSet<Loan> _active = [];

        /// <summary>The position of the visited statement, for reports.</summary>
        private (int Block, int Statement) _position;
        private bool _isReporting;

        public MethodAnalysis(MirProgram program, MirMethod method, ImmutableArray<CompilerDiagnostic>.Builder diagnostics)
        {
            _program = program;
            _method = method;
            _diagnostics = diagnostics;
        }

        public bool HasLoans => _method.ReturnType.IsReference || _method.Locals.Skip(_method.ParameterCount + 1).Any(l => l.Type.IsLoan);

        public void Run()
        {
            var atEntry = ForwardAnalysis.Solve(_method, ImmutableSortedSet<Loan>.Empty, Transfer, Join);
            _isReporting = true;
            for (int i = 0; i < atEntry.Length; i++)
            {
                _position = (i, 0);
                Transfer(atEntry[i], _method.Blocks[i]);
            }
        }

        /// <summary>A loan that is active on some path may be active after the join.</summary>
        private static ImmutableSortedSet<Loan> Join(ImmutableSortedSet<Loan> target, ImmutableSortedSet<Loan> incoming) =>
            ReferenceEquals(target, incoming) || incoming.IsSubsetOf(target) ? target : target.Union(incoming);

        private ImmutableSortedSet<Loan> Transfer(ImmutableSortedSet<Loan> atEntry, MirBlock block)
        {
            _active = atEntry;
            foreach (var statement in block.Statements)
            {
                switch (statement)
                {
                    case MirStatement.Assign { Value: MirRvalue.Borrow borrow } assign:
                        CheckBorrow(borrow.Place, borrow.IsExclusive, assign.Span);
                        Bind(assign.Destination.Root, borrow.Place, borrow.IsExclusive, assign.Span);
                        if (assign.Destination.Root == LocalId.Return)
                        {
                            CheckEscape(borrow.Place, assign.Span);
                        }

                        break;
                    case MirStatement.Assign { Value: MirRvalue.BorrowRange range } assign:
                        foreach (var bound in range.Bounds)
                        {
                            Read(bound, assign.Span);
                        }

                        CheckBorrow(range.Source, range.IsExclusive, assign.Span);
                        Bind(assign.Destination.Root, range.Source, range.IsExclusive, assign.Span);
                        if (assign.Destination.Root == LocalId.Return)
                        {
                            CheckEscape(range.Source, assign.Span);
                        }

                        break;
                    case MirStatement.Split split:
                        Read(split.Position, split.Span);
                        CheckBorrow(split.Source, isExclusive: true, split.Span);
                        Bind(split.First, split.Source, isExclusive: true, split.Span);
                        Bind(split.Second, split.Source, isExclusive: true, split.Span);
                        break;
                    case MirStatement.Assign { Value: MirRvalue.Hold hold } assign:
                        if (_active.FirstOrDefault(l => !l.IsShared && hold.Forbids(l.Place)) is { } exclusive)
                        {
                            Report(DiagnosticCodes.AccessWhileBorrowed, hold.Place, "cannot be read", exclusive, assign.Span);
                        }

                        _active = _active.Add(new Loan(hold.Place, IsShared: true, assign.Destination.Root, assign.Destination.Root, assign.Span, hold));
                        break;
                    case MirStatement.Assign assign:
                        Read(assign.Value, assign.Span);
                        Write(assign.Destination, assign.Span);
                        break;
                    case MirStatement.Replace replace:
                        Read(replace.Value, replace.Span);
                        Write(replace.Destination, replace.Span);
                        break;
                    case MirStatement.Check check:
                        Read(check.Place, check.Span);
                        break;
                    case MirStatement.Rebind rebind:
                        CheckBorrow(rebind.Place, _method.Locals[rebind.Reference.Index].Type.Kind == MirTypeKind.ExclusiveReference, rebind.Span);
                        break;
                    case MirStatement.Write write:
                        foreach (var part in write.Values)
                        {
                            Read(part, span: null);
                        }

                        break;
                    case MirStatement.WriteLineEnd:
                        break;
                    case MirStatement.StorageDead dead:
                        CheckEnd(dead.Local);
                        EndLoans(dead.Local);
                        break;
                    case MirStatement.Close close:
                        if (FirstLoan(new Place(close.Owner)) is { } lent)
                        {
                            Report(DiagnosticCodes.MoveWhileBorrowed, new Place(close.Owner), "cannot be closed", lent, close.Span);
                        }

                        break;
                    default:
                        throw new InvalidOperationException($"Unexpected statement {statement.GetType().Name}.");
                }

                _position.Statement++;
            }

            switch (block.Terminator)
            {
                case MirTerminator.CondBranch branch:
                    Read(branch.Condition, span: null);
                    break;

                case MirTerminator.Call call:
                    foreach (var argument in call.Arguments)
                    {
                        Read(argument, call.Span);
                    }

                    // All loans of a call last until it returns. The result is stored after that, and a returned reference
                    // keeps the loans of the references that it can come from.
                    var returned = call.Destination is { } result ? Transferred(call, result.Root) : [];
                    foreach (var reference in call.Arguments.OfType<MirOperand.Move>())
                    {
                        EndLoans(reference.Source);
                    }

                    if (call.Destination is { } destination)
                    {
                        Write(destination, call.Span);
                    }

                    _active = _active.Union(returned);
                    break;
            }

            return _active;
        }

        private void CheckBorrow(Place place, bool isExclusive, SourceSpan? span)
        {
            ReadIndexes(place, span);
            if (FirstLoan(place) is { } existing && (isExclusive || !existing.IsShared))
            {
                string how = isExclusive ? "exclusively" : "again";
                Report(DiagnosticCodes.ConflictingBorrow, place, $"cannot be borrowed {how}", existing, span);
            }
        }

        private void Read(MirRvalue value, SourceSpan? span)
        {
            switch (value)
            {
                case MirRvalue.Use use:
                    Read(use.Operand, span);
                    break;
                case MirRvalue.Unary unary:
                    Read(unary.Operand, span);
                    break;
                case MirRvalue.Binary binary:
                    Read(binary.Left, span);
                    Read(binary.Right, span);
                    break;
                case MirRvalue.Convert convert:
                    Read(convert.Operand, span);
                    break;
                case MirRvalue.Construct construct:
                    foreach (var field in construct.Fields)
                    {
                        Read(field, span);
                    }

                    break;
                case MirRvalue.NewArray array:
                    foreach (var element in array.Elements)
                    {
                        Read(element, span);
                    }

                    break;
                case MirRvalue.AllocateArray allocate:
                    Read(allocate.Length, span);
                    break;
                case MirRvalue.Share share:
                    Read(share.Place, span);
                    break;
                case MirRvalue.Join join:
                    foreach (var piece in join.Pieces)
                    {
                        if (piece.Characters is { } place)
                        {
                            Read(place, span);
                        }

                        foreach (var operand in piece.Operands)
                        {
                            Read(operand, span);
                        }
                    }

                    break;
                case MirRvalue.Repeat repeat:
                    Read(repeat.Character, span);
                    Read(repeat.Count, span);
                    break;
                case MirRvalue.LengthOf { Place: { Path: [MirProjection.Referent], Root: var lender } } when _method.Locals[lender.Index].Type.IsSpan:
                    break; // It is in the span, not in what the span lends.
                case MirRvalue.LengthOf length:
                    Read(length.Place, span);
                    break;
                case MirRvalue.IsNull test:
                    Read(test.Place, span);
                    break;
                case MirRvalue.Take take:
                    Move(take.Place, span);
                    break;
                case MirRvalue.IsClass test:
                    Read(test.Place, span);
                    break;
                case MirRvalue.Upcast upcast:
                    Move(new Place(upcast.Source), span);
                    break;
                case MirRvalue.Downcast downcast:
                    Move(new Place(downcast.Source), span);
                    break;
                case MirRvalue.Wrap wrap:
                    Move(new Place(wrap.Source), span);
                    break;
                case MirRvalue.Unwrap unwrap:
                    Move(new Place(unwrap.Source), span);
                    break;
                case MirRvalue.SystemCall call:
                    foreach (var argument in call.Arguments)
                    {
                        Read(argument, span);
                    }

                    break;
                case MirRvalue.OpenFile open:
                    Read(open.Path, span);
                    break;
                case MirRvalue.Transfer transfer:
                    Read(transfer.Handle, span);
                    Read(transfer.Start, span);
                    Read(transfer.Count, span);
                    if (transfer.IsWrite)
                    {
                        Read(transfer.Buffer, span);
                    }
                    else
                    {
                        Write(transfer.Buffer, span);
                    }

                    break;
                case MirRvalue.ReadInput or MirRvalue.RandomSeed or MirRvalue.LendNull or MirRvalue.ConstSlice:
                    break;
                default:
                    throw new InvalidOperationException($"Unknown rvalue {value.GetType().Name}.");
            }
        }

        private void Read(MirOperand operand, SourceSpan? span)
        {
            switch (operand)
            {
                case MirOperand.Copy copy:
                    Read(copy.Place, span);
                    break;
                case MirOperand.Move move:
                    Move(new Place(move.Source), span);
                    break;
            }
        }

        private void Move(Place source, SourceSpan? span)
        {
            if (FirstLoan(source) is { } loan)
            {
                Report(DiagnosticCodes.MoveWhileBorrowed, source, "cannot be moved", loan, span);
            }
        }

        private void Read(Place place, SourceSpan? span)
        {
            ReadIndexes(place, span);
            if (FirstLoan(place) is { IsShared: false } loan)
            {
                Report(DiagnosticCodes.AccessWhileBorrowed, place, "cannot be read", loan, span);
            }
        }

        private void ReadIndexes(Place place, SourceSpan? span)
        {
            foreach (var index in place.Indexes)
            {
                Read(new Place(index), span);
            }
        }

        private void Write(Place destination, SourceSpan? span)
        {
            ReadIndexes(destination, span);
            if (FirstLoan(destination) is { } loan)
            {
                Report(DiagnosticCodes.AccessWhileBorrowed, destination, "cannot be assigned", loan, span);
            }
        }

        /// <summary>An exclusive loan that overlaps the place if there is one, otherwise any loan that does.</summary>
        private Loan? FirstLoan(Place place)
        {
            if (_active.IsEmpty)
            {
                return null;
            }

            int next = ~_active.IndexOf(new Loan(new Place(place.Root), IsShared: false, new LocalId(-1), new LocalId(-1)));
            for (; next < _active.Count && _active[next].Place.Root == place.Root; next++)
            {
                if (_active[next].Overlaps(place))
                {
                    return _active[next];
                }
            }

            return null;
        }

        /// <summary>A reference holds the loan of its place, and every loan of the reference that leads there.</summary>
        private void Bind(LocalId reference, Place place, bool isExclusive, SourceSpan? span)
        {
            var inherited = place.IsReferent ? _active.Where(l => l.Holder == place.Root).Select(l => l with { Holder = reference }) : [];
            _active = _active.Union(inherited.Append(new Loan(place, !isExclusive, reference, reference, span)));
        }

        /// <summary>
        /// For a call that returns a reference: the loans of the arguments for reference parameters that are not scoped, now
        /// held by the result, see ADR-0025.
        /// </summary>
        private IEnumerable<Loan> Transferred(MirTerminator.Call call, LocalId result)
        {
            var callee = _program.Methods[call.Callee.Index];
            if (!callee.ReturnType.IsReference)
            {
                return [];
            }

            return call.Arguments
                .Select((argument, i) => (Argument: argument, Parameter: callee.Locals[i + 1]))
                .Where(a => a.Parameter is { Type.IsReference: true, IsScoped: false } && a.Argument is MirOperand.Move)
                .SelectMany(a => LoansOf(((MirOperand.Move)a.Argument).Source, call.Span)
                    .Select(l => l with { Holder = result, IsShared = l.IsShared || a.Parameter.Type.Kind == MirTypeKind.SharedReference }))
                .ToArray();
        }

        /// <summary>What a reference holds. A parameter only lends what it refers to.</summary>
        private IEnumerable<Loan> LoansOf(LocalId reference, SourceSpan? span) =>
            _method.Locals[reference.Index] is { Kind: MirLocalKind.Parameter, Type.Kind: var kind }
                ? [new Loan(new Place(reference).Referent(), kind == MirTypeKind.SharedReference, reference, reference, span)]
                : _active.Where(l => l.Holder == reference);

        /// <summary>
        /// The returned reference may only lead to places behind reference parameters that are not scoped, because only these
        /// outlive the method. The reference holds the loans of every reference on the way, so these are all of its roots.
        /// </summary>
        private void CheckEscape(Place returned, SourceSpan? span)
        {
            foreach (var loan in _active.Where(l => l.Holder == LocalId.Return))
            {
                var root = _method.Locals[loan.Place.Root.Index];
                bool isBehindReference = loan.Place.IsReferent && root.Type.IsReference && root.Id != LocalId.Return;
                if (isBehindReference && !(root.Kind == MirLocalKind.Parameter && root.IsScoped))
                {
                    continue;
                }

                if (_isReporting)
                {
                    bool isLent = _method.Locals[LocalId.Return.Index].Type.IsLent;
                    string subject = MirFacts.Describe(_program, _method, returned) is { } name ? $"'{name}'" : isLent ? "this object" : "this place";
                    string reason = root switch
                    {
                        { Kind: MirLocalKind.Parameter, IsScoped: true, Name: "this" } => "C# lends 'this' to a method of a struct only for the call; a static method that takes the struct with 'in' or 'ref' can do it",
                        { Kind: MirLocalKind.Parameter, IsScoped: true } => $"the caller lends '{root.Name}' only for the call: the parameter is scoped",
                        { Name: { } owner } => $"'{owner}' belongs to the method and ends with it",
                        _ => $"it is in a temporary {(root.Type.IsOwner || root.Type.IsSharedObject ? "object" : "value")} that belongs to the method and ends with it",
                    };
                    _diagnostics.Add(new CompilerDiagnostic(
                        DiagnosticCodes.EscapingReference,
                        DiagnosticSeverity.Error,
                        isLent
                            ? $"{subject} cannot be lent to the caller, because {reason}"
                            : $"{subject} cannot be returned by reference, because {reason}",
                        span ?? throw new InvalidOperationException($"{_method.Name}: a returned reference without a source location.")) { Method = _method.Id });
                }

                return;
            }
        }

        /// <summary>
        /// A variable that is assigned a span can live longer than what the span refers to, see ADR-0050. This reports the loan, because
        /// the end of a block has no operation in C#. <see cref="CheckEscape"/> reports a returned one.
        /// </summary>
        private void CheckEnd(LocalId ended)
        {
            var local = _method.Locals[ended.Index];
            var whole = new Place(ended);
            if (local.Type.IsLoan || _active.Where(l => l.Holder != LocalId.Return && _method.Locals[l.Holder.Index].Type.IsSpan && l.Overlaps(whole)).ToArray() is not [var loan, ..] lost)
            {
                return;
            }

            _active = _active.Except(lost); // This is the error. The next round of a loop has a new owner, which would give another one.
            if (!_isReporting)
            {
                return;
            }

            string kind = local.Type.IsText ? "string" : local.Type.Kind == MirTypeKind.Array ? "array" : "object";
            string message = local.Name is { } name
                ? $"'{name}' is freed at the end of its block, but the loan that starts here {Reason(loan.Holder)}; declare '{name}' outside of the block"
                : $"the new {kind} is freed at the end of the block, but the loan that starts here {Reason(loan.Holder)}; put it into a variable outside of the block";
            if (!_diagnostics.Any(d => d.Code == DiagnosticCodes.EscapingReference && d.Method == _method.Id && d.Span == loan.Span))
            {
                _diagnostics.Add(new CompilerDiagnostic(DiagnosticCodes.EscapingReference, DiagnosticSeverity.Error, message, loan.Span) { Method = _method.Id });
            }
        }

        /// <summary>
        /// Ends the loans that a local holds. Loans of places behind it are over as well, because nothing can use the local
        /// any more. What is derived from it has all of its loans. Those of a scoped parameter stay, because it has no loans itself,
        /// and <see cref="CheckEscape"/> has to find where the reference leads.
        /// </summary>
        private void EndLoans(LocalId local)
        {
            bool isScoped = _method.Locals[local.Index] is { Kind: MirLocalKind.Parameter, IsScoped: true };
            _active = _active.Except(_active.Where(l => l.Holder == local || (!isScoped && l.Place.Root == local && l.Place.IsReferent)));
        }

        private void Report(string code, Place accessed, string problem, Loan loan, SourceSpan? span)
        {
            if (!_isReporting)
            {
                return;
            }

            if (span is null || loan.Span is not { } origin)
            {
                throw new InvalidOperationException($"{_method.Name}: {code} on {loan.Place} without a source location.");
            }

            // What a loop over a collection refers to has no name in the source.
            string subject = Quote(accessed) ?? "this place";
            string? borrowed = Quote(loan.Place);
            string kind = loan.IsShared ? "shared" : "exclusive";
            _diagnostics.Add(new CompilerDiagnostic(
                code,
                DiagnosticSeverity.Error,
                loan.Hold is null
                    ? $"{subject} {problem}; the {kind} loan{(borrowed is null || borrowed == subject ? "" : $" of {borrowed}")} from line {origin.StartLine}, column {origin.StartColumn} {Reason(loan.Holder)}"
                    : $"{subject} {problem}; C# has already loaded {borrowed ?? "the object"} at line {origin.StartLine}, column {origin.StartColumn}, "
                        + "so it must stay in its place until the assignment, call or index that needs it"
                        + (MayBeOtherElement(loan.Place, accessed) ? "; the compiler does not tell elements apart by their indexes" : ""),
                span) { Method = _method.Id });
        }

        /// <summary>The place as C# writes it, in quotes, or null.</summary>
        private string? Quote(Place place) => MirFacts.Describe(_program, _method, place) is { } name ? $"'{name}'" : null;

        /// <summary>
        /// Whether a hold conflicts with an access only because two indexes are not known to be equal, as in
        /// <c>a[0]!.Next = Take(ref a[1]);</c>. Only then does the message name the indexes.
        /// </summary>
        private bool MayBeOtherElement(Place held, Place accessed) =>
            held.Path.Zip(accessed.WithoutNonNull().Path).Any(p => p is (MirProjection.Index first, MirProjection.Index second) && !IsSameIndex(first.Local, second.Local));

        /// <summary>
        /// Whether two indexes are written the same: the same constant, as for <c>a[0]</c> twice, or the same variable, as for
        /// <c>a[i]</c> twice. Only the message depends on this, so it does not matter that the variable can change between.
        /// </summary>
        private bool IsSameIndex(LocalId first, LocalId second) => first == second || (SourceOf(first) is { } source && source == SourceOf(second));

        /// <summary>The constant or variable that a temporary index copies, which is all that it is assigned.</summary>
        private MirOperand? SourceOf(LocalId local)
        {
            if (_method.Locals[local.Index].Name is not null || _method.Blocks.Any(b => b.Terminator is MirTerminator.Call { Destination.Root: var root } && root == local))
            {
                return null;
            }

            var values = _method.Blocks.SelectMany(b => b.Statements).OfType<MirStatement.Assign>().Where(a => a.Destination.Root == local).Take(2).ToArray();
            return values switch
            {
                [{ Destination.IsLocal: true, Value: MirRvalue.Use { Operand: MirOperand.ConstInteger constant } }] => constant,
                [{ Destination.IsLocal: true, Value: MirRvalue.Use { Operand: MirOperand.Copy { Place: { IsLocal: true, Root: var root } } copy } }]
                    when _method.Locals[root.Index].Name is not null => copy,
                _ => null,
            };
        }

        /// <summary>Why a loan is still active.</summary>
        private string Reason(LocalId holder) => _method.Locals[holder.Index].Name is { } reference
            ? MirFacts.FindNextUse(_method, holder, _position.Block, _position.Statement + 1) is { } use
                ? $"is still needed, because '{reference}' is used at line {use.StartLine}, column {use.StartColumn}"
                : $"is still needed for '{reference}'"
            : "lasts until the end of the call, assignment or loop that needs it";
    }
}

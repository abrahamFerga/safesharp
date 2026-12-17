using System.Collections.Immutable;
using SafeSharp.IR;

namespace SafeSharp.Analysis;

/// <summary>
/// Lexical borrow checking, as specified in ADR-0006 and ADR-0009. Computes which loans are active at every point and
/// reports every access to a borrowed place that its loans do not permit.
/// </summary>
public static class BorrowAnalysis
{
    /// <summary>Requires a program accepted by <see cref="MirVerifier.CheckLowered"/>.</summary>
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

    /// <summary>A loan of a place. The order groups the loans of one variable and puts exclusive ones first.</summary>
    /// <param name="Reference">The reference local that identifies the loan.</param>
    private sealed record Loan(Place Place, bool IsShared, int Reference, SourceSpan? Span = null) : IComparable<Loan>
    {
        public int CompareTo(Loan? other) => other is null
            ? 1
            : (Place.Root.Index, IsShared, Reference).CompareTo((other.Place.Root.Index, other.IsShared, other.Reference));

        /// <summary>
        /// Whether the two places can share memory. Different fields of the same object cannot, whatever comes after them.
        /// Different indexes can be equal.
        /// </summary>
        public bool Overlaps(Place other) => Place.Root == other.Root
            && !Place.Path.Zip(other.Path).Any(p => p is (MirProjection.Field first, MirProjection.Field second) && first != second);
    }

    private sealed class MethodAnalysis
    {
        private readonly MirProgram _program;
        private readonly MirMethod _method;
        private readonly ImmutableArray<CompilerDiagnostic>.Builder _diagnostics;

        /// <summary>By reference local, which is bound by one statement only.</summary>
        private readonly Dictionary<int, Loan> _loans = [];
        private ImmutableSortedSet<Loan> _active = [];
        private bool _isReporting;

        public MethodAnalysis(MirProgram program, MirMethod method, ImmutableArray<CompilerDiagnostic>.Builder diagnostics)
        {
            _program = program;
            _method = method;
            _diagnostics = diagnostics;
            foreach (var assign in method.Blocks.SelectMany(b => b.Statements).OfType<MirStatement.Assign>())
            {
                if (assign.Value is MirRvalue.Borrow borrow)
                {
                    int reference = assign.Destination.Root.Index;
                    _loans.Add(reference, new Loan(borrow.Place, !borrow.IsExclusive, reference, assign.Span));
                }
            }
        }

        public bool HasLoans => _loans.Count > 0;

        public void Run()
        {
            var atEntry = ForwardAnalysis.Solve(_method, ImmutableSortedSet<Loan>.Empty, Transfer, Join);
            _isReporting = true;
            for (int i = 0; i < atEntry.Length; i++)
            {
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
                        Borrow(borrow, assign);
                        break;
                    case MirStatement.Assign assign:
                        Read(assign.Value, assign.Span);
                        Write(assign.Destination, assign.Span);
                        break;
                    case MirStatement.Replace replace:
                        Read(replace.Value, replace.Span);
                        Write(replace.Destination, replace.Span);
                        break;
                    case MirStatement.CheckIndex check:
                        Read(check.Place, check.Span);
                        break;
                    case MirStatement.Write write:
                        Read(write.Value, span: null);
                        break;
                    case MirStatement.StorageDead dead:
                        EndLoan(dead.Local);
                        break;
                    default:
                        throw new InvalidOperationException($"Unexpected statement {statement.GetType().Name}.");
                }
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

                    // All loans of a call last until it returns. The result is stored after that.
                    foreach (var reference in call.Arguments.OfType<MirOperand.Move>())
                    {
                        EndLoan(reference.Source);
                    }

                    if (call.Destination is { } destination)
                    {
                        Write(destination, call.Span);
                    }

                    break;
            }

            return _active;
        }

        private void Borrow(MirRvalue.Borrow borrow, MirStatement.Assign assign)
        {
            ReadIndexes(borrow.Place, assign.Span);
            if (FirstLoan(borrow.Place) is { } existing && (borrow.IsExclusive || !existing.IsShared))
            {
                string how = borrow.IsExclusive ? "exclusively" : "again";
                Report(DiagnosticCodes.ConflictingBorrow, borrow.Place, $"cannot be borrowed {how}", existing, assign.Span);
            }

            _active = _active.Add(_loans[assign.Destination.Root.Index]);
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
                case MirRvalue.AllocateArray allocate:
                    Read(allocate.Length, span);
                    break;
                case MirRvalue.LengthOf length:
                    Read(length.Place, span);
                    break;
                case MirRvalue.ReadInput:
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
                case MirOperand.Move { Source: var source } when FirstLoan(new Place(source)) is { } loan:
                    Report(DiagnosticCodes.MoveWhileBorrowed, new Place(source), "cannot be moved", loan, span);
                    break;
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

            int next = ~_active.IndexOf(new Loan(new Place(place.Root), IsShared: false, Reference: -1));
            for (; next < _active.Count && _active[next].Place.Root == place.Root; next++)
            {
                if (_active[next].Overlaps(place))
                {
                    return _active[next];
                }
            }

            return null;
        }

        private void EndLoan(LocalId local)
        {
            if (_loans.TryGetValue(local.Index, out var loan))
            {
                _active = _active.Remove(loan);
            }
        }

        private void Report(string code, Place accessed, string problem, Loan loan, SourceSpan? span)
        {
            if (!_isReporting)
            {
                return;
            }

            if (_method.Locals[accessed.Root.Index].Name is not { } root || span is null || loan.Span is not { } origin)
            {
                throw new InvalidOperationException($"{_method.Name}: {code} on {loan.Place} without a source location.");
            }

            string name = Describe(accessed, root);
            string borrowed = Describe(loan.Place, root);
            string kind = loan.IsShared ? "shared" : "exclusive";
            string end = _method.Locals[loan.Reference].Name is { } reference
                ? $"until the end of the block that declares '{reference}'"
                : "until the end of the call, assignment or loop that needs it";
            _diagnostics.Add(new CompilerDiagnostic(
                code,
                DiagnosticSeverity.Error,
                $"'{name}' {problem}; the {kind} loan{(borrowed == name ? "" : $" of '{borrowed}'")} from line {origin.StartLine}, column {origin.StartColumn} lasts {end}",
                span));
        }

        /// <summary>The place as C# writes it.</summary>
        private string Describe(Place place, string root)
        {
            string text = root;
            var type = _method.Locals[place.Root.Index].Type;
            foreach (var projection in place.Path)
            {
                if (projection is MirProjection.Field { Id: var id })
                {
                    var field = _program.Classes[type.Class.Index].Fields[id.Index];
                    text = $"{text}.{field.Name}";
                    type = field.Type;
                }
                else
                {
                    text += projection is MirProjection.Index ? "[...]" : "";
                    type = type.Element ?? MirType.Char;
                }
            }

            return text;
        }
    }
}

using System.Collections.Immutable;
using SafeSharp.IR;

namespace SafeSharp.Analysis;

/// <summary>
/// Lexical borrow checking, as specified in ADR-0006. Computes which loans are active at every point and reports every
/// access to a borrowed variable that its loans do not permit.
/// </summary>
public static class BorrowAnalysis
{
    /// <summary>Requires a program accepted by <see cref="MirVerifier.CheckLowered"/>.</summary>
    public static ImmutableArray<CompilerDiagnostic> Run(MirProgram program)
    {
        var diagnostics = ImmutableArray.CreateBuilder<CompilerDiagnostic>();
        foreach (var method in program.Methods)
        {
            var analysis = new MethodAnalysis(method, diagnostics);
            if (analysis.HasLoans)
            {
                analysis.Run();
            }
        }

        return diagnostics.ToImmutable();
    }

    /// <summary>
    /// A loan of a whole root variable. The order groups the loans of one root and puts exclusive ones first, so the
    /// first loan of a root shows everything that a check needs.
    /// </summary>
    /// <param name="Reference">The reference local that identifies the loan.</param>
    private sealed record Loan(int Root, bool IsShared, int Reference, SourceSpan? Span = null) : IComparable<Loan>
    {
        public int CompareTo(Loan? other) =>
            other is null ? 1 : (Root, IsShared, Reference).CompareTo((other.Root, other.IsShared, other.Reference));
    }

    private sealed class MethodAnalysis
    {
        private readonly MirMethod _method;
        private readonly ImmutableArray<CompilerDiagnostic>.Builder _diagnostics;

        /// <summary>By reference local, which is bound by one statement only.</summary>
        private readonly Dictionary<int, Loan> _loans = [];
        private ImmutableSortedSet<Loan> _active = [];
        private bool _isReporting;

        public MethodAnalysis(MirMethod method, ImmutableArray<CompilerDiagnostic>.Builder diagnostics)
        {
            _method = method;
            _diagnostics = diagnostics;
            foreach (var assign in method.Blocks.SelectMany(b => b.Statements).OfType<MirStatement.Assign>())
            {
                if (assign.Value is MirRvalue.Borrow borrow)
                {
                    int reference = assign.Destination.Root.Index;
                    _loans.Add(reference, new Loan(borrow.Place.Root.Index, !borrow.IsExclusive, reference, assign.Span));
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
            ReadIndex(borrow.Place, assign.Span);
            if (FirstLoan(borrow.Place.Root) is { } existing && (borrow.IsExclusive || !existing.IsShared))
            {
                string how = borrow.IsExclusive ? "exclusively" : "again";
                Report(DiagnosticCodes.ConflictingBorrow, $"cannot be borrowed {how}", existing, assign.Span);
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
                case MirRvalue.AllocateArray allocate:
                    Read(allocate.Length, span);
                    break;
                case MirRvalue.ArrayLength length:
                    ReadVariable(length.Array, span);
                    break;
                case MirRvalue.Allocate:
                    break;
                default:
                    throw new InvalidOperationException($"Unknown rvalue {value.GetType().Name}.");
            }
        }

        private void Read(MirOperand operand, SourceSpan? span)
        {
            switch (operand)
            {
                case MirOperand.Copy { Place: { IsReferent: false } place }:
                    ReadIndex(place, span);
                    ReadVariable(place.Root, span);
                    break;
                case MirOperand.Move move when FirstLoan(move.Source) is { } loan:
                    Report(DiagnosticCodes.MoveWhileBorrowed, "cannot be moved", loan, span);
                    break;
            }
        }

        private void ReadIndex(Place place, SourceSpan? span)
        {
            if (place.Index is { } index)
            {
                ReadVariable(index, span);
            }
        }

        private void ReadVariable(LocalId root, SourceSpan? span)
        {
            if (FirstLoan(root) is { IsShared: false } loan)
            {
                Report(DiagnosticCodes.AccessWhileBorrowed, "cannot be read", loan, span);
            }
        }

        private void Write(Place destination, SourceSpan? span)
        {
            ReadIndex(destination, span);
            if (!destination.IsReferent && FirstLoan(destination.Root) is { } loan)
            {
                Report(DiagnosticCodes.AccessWhileBorrowed, "cannot be assigned", loan, span);
            }
        }

        /// <summary>An exclusive loan of the variable if there is one, otherwise any loan of it.</summary>
        private Loan? FirstLoan(LocalId root)
        {
            int next = ~_active.IndexOf(new Loan(root.Index, IsShared: false, Reference: -1));
            return next < _active.Count && _active[next].Root == root.Index ? _active[next] : null;
        }

        private void EndLoan(LocalId local)
        {
            if (_loans.TryGetValue(local.Index, out var loan))
            {
                _active = _active.Remove(loan);
            }
        }

        private void Report(string code, string problem, Loan loan, SourceSpan? span)
        {
            if (!_isReporting)
            {
                return;
            }

            string? name = _method.Locals[loan.Root].Name;
            if (name is null || span is null || loan.Span is not { } origin)
            {
                throw new InvalidOperationException($"{_method.Name}: {code} on {new LocalId(loan.Root)} without a source location.");
            }

            string kind = loan.IsShared ? "shared" : "exclusive";
            string end = _method.Locals[loan.Reference].Name is { } reference
                ? $"until the end of the block that declares '{reference}'"
                : "until the call returns";
            _diagnostics.Add(new CompilerDiagnostic(
                code,
                DiagnosticSeverity.Error,
                $"'{name}' {problem}; the {kind} loan from line {origin.StartLine}, column {origin.StartColumn} lasts {end}",
                span));
        }
    }
}

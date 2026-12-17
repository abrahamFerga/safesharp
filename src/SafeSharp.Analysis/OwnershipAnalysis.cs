using System.Collections.Immutable;
using SafeSharp.IR;

namespace SafeSharp.Analysis;

/// <param name="Program">The program with explicit drops, or null if there are errors.</param>
public sealed record OwnershipResult(MirProgram? Program, ImmutableArray<CompilerDiagnostic> Diagnostics);

/// <summary>
/// Move checking and drop elaboration, as specified in ADR-0005. Computes which locals own an object at every point,
/// reports uses of moved owners, and makes every free explicit. It also reports string fields that a constructor reads
/// before it assigns them, because these would be null.
/// </summary>
public static class OwnershipAnalysis
{
    /// <summary>Requires a program accepted by <see cref="MirVerifier.CheckLowered"/>.</summary>
    public static OwnershipResult Run(MirProgram program)
    {
        var diagnostics = ImmutableArray.CreateBuilder<CompilerDiagnostic>();
        var methods = program.Methods
            .Select(m => m.Locals.Any(IsTracked) ? new MethodAnalysis(m, diagnostics).Run() : m)
            .ToImmutableArray();
        return diagnostics.Count > 0
            ? new OwnershipResult(null, diagnostics.ToImmutable())
            : new OwnershipResult(program with { Methods = methods }, []);
    }

    /// <summary>A string parameter always has a value, and so has a temporary local.</summary>
    private static bool IsTracked(MirLocal local) => local.Type.IsOwner || local is { Kind: MirLocalKind.User, Type.Kind: MirTypeKind.String };

    /// <summary>What is known about one owner. The default value means that it never owned an object on any path.</summary>
    /// <param name="Live">Owns an object on every path.</param>
    /// <param name="Partial">Not live, but live on some path into an earlier join.</param>
    /// <param name="MovedAt">The first move in source order that can reach this point.</param>
    private readonly record struct OwnerState(bool Live, bool Partial = false, SourceSpan? MovedAt = null)
    {
        public static OwnerState Join(OwnerState a, OwnerState b) => a.Live && b.Live
            ? a
            : new OwnerState(Live: false, a.Live || b.Live || a.Partial || b.Partial, First(a.MovedAt, b.MovedAt));

        private static SourceSpan? First(SourceSpan? a, SourceSpan? b) =>
            a is null || (b is not null && (b.StartLine, b.StartColumn).CompareTo((a.StartLine, a.StartColumn)) < 0) ? b : a;
    }

    private sealed class MethodAnalysis(MirMethod method, ImmutableArray<CompilerDiagnostic>.Builder diagnostics)
    {
        private static readonly ImmutableSortedDictionary<int, OwnerState> Empty = ImmutableSortedDictionary<int, OwnerState>.Empty;

        /// <summary>By local index; locals in the default state are absent, which keeps the many temporaries out.</summary>
        private ImmutableSortedDictionary<int, OwnerState> _state = Empty;

        /// <summary>Receives the elaborated statements. Null while iterating, when nothing is reported either.</summary>
        private List<MirStatement>? _output;

        public MirMethod Run()
        {
            // A join can only make an owner less live, more partial or moved earlier, so the iteration ends.
            var parameters = Empty.AddRange(Enumerable.Range(1, method.ParameterCount)
                .Where(i => method.Locals[i].Type.IsOwner)
                .Select(i => KeyValuePair.Create(i, new OwnerState(Live: true))));
            var atEntry = ForwardAnalysis.Solve(method, parameters, Transfer, Join);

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

        private ImmutableSortedDictionary<int, OwnerState> Transfer(ImmutableSortedDictionary<int, OwnerState> atEntry, MirBlock block)
        {
            _state = atEntry;
            Visit(block);
            return _state;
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
            ImmutableSortedDictionary<int, OwnerState>[] atEntry,
            List<MirBlock> blocks)
        {
            MirStatement[] DropsFor(BlockId successor) => ReferenceEquals(_state, atEntry[successor.Index]) ? [] :
            [
                .. _state
                    .Where(s => s.Value.Live && method.Locals[s.Key].Type.IsOwner && !atEntry[successor.Index].GetValueOrDefault(s.Key).Live)
                    .Reverse()
                    .Select(s => new MirStatement.Drop(new LocalId(s.Key))),
            ];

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
                case MirTerminator.Return:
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
                        Visit(assign.Value, assign.Span);
                        Write(assign.Destination, assign.Span);
                        _output?.Add(assign);
                        break;

                    case MirStatement.Replace replace:
                        Visit(replace.Value, replace.Span);
                        CheckUse(replace.Destination, replace.Span);
                        _output?.Add(replace);
                        break;

                    case MirStatement.CheckIndex check:
                        CheckUse(check.Place, check.Span);
                        _output?.Add(check);
                        break;

                    case MirStatement.Write:
                        _output?.Add(statement); // Never an owner.
                        break;

                    case MirStatement.StorageDead dead when method.Locals[dead.Local.Index].Type.IsReference:
                        _output?.Add(dead);
                        break;

                    case MirStatement.StorageDead dead:
                        if (_state.GetValueOrDefault(dead.Local.Index).Live)
                        {
                            _output?.Add(new MirStatement.Drop(dead.Local));
                        }

                        _state = _state.Remove(dead.Local.Index);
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

                case MirTerminator.Return when method.ReturnType.IsOwner:
                    Move(LocalId.Return, span: null);
                    break;
            }
        }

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
                case MirRvalue.AllocateArray allocate:
                    Visit(allocate.Length, span);
                    break;
                case MirRvalue.LengthOf length:
                    CheckUse(length.Place, span);
                    break;
                case MirRvalue.Borrow borrow:
                    CheckUse(borrow.Place, span);
                    break;
                case MirRvalue.ReadInput:
                    break;
                default:
                    throw new InvalidOperationException($"Unknown rvalue {value.GetType().Name}.");
            }
        }

        private void Visit(MirOperand operand, SourceSpan? span)
        {
            switch (operand)
            {
                case MirOperand.Move move when method.Locals[move.Source.Index].Type.IsOwner:
                    Move(move.Source, span);
                    break;
                case MirOperand.Copy copy:
                    CheckUse(copy.Place, span);
                    break;
            }
        }

        private void Move(LocalId source, SourceSpan? span)
        {
            CheckUse(new Place(source), span);

            // Only variables can be named again. Forgetting temporaries keeps the state small.
            _state = IsVariable(source)
                ? _state.SetItem(source.Index, new OwnerState(Live: false, MovedAt: span))
                : _state.Remove(source.Index);
        }

        private void Write(Place destination, SourceSpan? span)
        {
            var root = destination.Root;
            if (!destination.IsLocal)
            {
                CheckUse(destination, span);
            }
            else if (IsTracked(method.Locals[root.Index]))
            {
                // The value was already evaluated, so nothing needs the previous object any more.
                if (method.Locals[root.Index].Type.IsOwner && _state.GetValueOrDefault(root.Index).Live)
                {
                    _output?.Add(new MirStatement.Drop(root));
                }

                _state = _state.SetItem(root.Index, new OwnerState(Live: true));
            }
        }

        private void CheckUse(Place place, SourceSpan? span)
        {
            var owner = place.Root;
            if (_output is null || !IsTracked(method.Locals[owner.Index]))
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
                // The official compiler reports this for locals, but only warns about fields.
                string when = state.Partial ? "on every path" : "yet";
                Report(DiagnosticCodes.UnassignedField, owner, $"the field '{name}' has not been assigned {when}", span);
                return;
            }

            string move = $"moved at line {at.StartLine}, column {at.StartColumn}";
            if (state.Partial)
            {
                Report(DiagnosticCodes.MaybeMoved, owner, $"'{name}' may not own an object here; it can be {move}", span);
            }
            else
            {
                Report(DiagnosticCodes.UseAfterMove, owner, $"'{name}' no longer owns an object; it was {move}", span);
            }
        }

        private bool IsVariable(LocalId local) =>
            method.Locals[local.Index].Kind is MirLocalKind.Parameter or MirLocalKind.User;

        private void Report(string code, LocalId local, string message, SourceSpan? span)
        {
            if (!IsVariable(local) || span is null)
            {
                throw new InvalidOperationException($"{method.Name}: {code} on {local}, which no source code can name.");
            }

            diagnostics.Add(new CompilerDiagnostic(code, DiagnosticSeverity.Error, message, span));
        }
    }
}

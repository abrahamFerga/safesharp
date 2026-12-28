using System.Collections.Immutable;
using SafeSharp.IR;

namespace SafeSharp.Analysis;

/// <summary>
/// Decides where local references end, as specified in ADR-0025. A reference is live at a point if some path from there
/// uses it before it is bound again. This inserts <see cref="MirStatement.StorageDead"/> where a reference stops being
/// live, so that every later analysis sees exact loans. Parameters live as long as the method.
/// </summary>
public static class ReferenceLiveness
{
    /// <summary>Requires a program accepted by <see cref="MirVerifier.CheckLowered"/>.</summary>
    public static MirProgram Run(MirProgram program) => program with
    {
        Methods = [.. program.Methods.Select(m => m.Locals.Any(IsTracked) ? new MethodAnalysis(m).Run() : m)],
    };

    private static bool IsTracked(MirLocal local) => local.Type.IsReference && (local.Kind is MirLocalKind.User or MirLocalKind.Temporary);

    private sealed class MethodAnalysis
    {
        private readonly MirMethod _method;

        /// <summary>For every hold of a place behind a local reference, that reference. The hold needs it until it ends.</summary>
        private readonly Dictionary<LocalId, LocalId> _held = [];

        /// <summary>The references that are live at the start of every block.</summary>
        private readonly HashSet<LocalId>[] _atEntry;

        public MethodAnalysis(MirMethod method)
        {
            _method = method;
            foreach (var assign in method.Blocks.SelectMany(b => b.Statements).OfType<MirStatement.Assign>())
            {
                if (assign.Value is MirRvalue.Hold { Place.Root: var root } && IsTracked(root))
                {
                    _held[assign.Destination.Root] = root;
                }
            }

            _atEntry = [.. method.Blocks.Select(_ => new HashSet<LocalId>())];
        }

        public MirMethod Run()
        {
            Solve();
            var blocks = new MirBlock?[_method.Blocks.Length].ToList();
            var edgesInto = new int[blocks.Count];
            edgesInto[0] = 1; // The call of the method.
            foreach (var successor in _method.Blocks.SelectMany(b => b.Terminator.Successors))
            {
                edgesInto[successor.Index]++;
            }

            // Where only one edge leads into a block, references that end on the edge can end in the block.
            var atStart = new List<LocalId>[blocks.Count];
            for (int i = 0; i < _method.Blocks.Length; i++)
            {
                blocks[i] = InsertEnds(i, edgesInto, atStart, blocks);
            }

            return _method with
            {
                Blocks = [.. blocks.Select((b, i) => i < atStart.Length && atStart[i] is { } ended ? b! with { Statements = [.. Ends(ended), .. b.Statements] } : b!)],
            };
        }

        private bool IsTracked(LocalId local) => ReferenceLiveness.IsTracked(_method.Locals[local.Index]);

        /// <summary>The sets only grow, so the iteration ends.</summary>
        private void Solve()
        {
            var predecessors = _method.Blocks.Select(_ => new List<int>()).ToArray();
            var pending = new Stack<int>();
            var isPending = new bool[_method.Blocks.Length];
            for (int i = 0; i < _method.Blocks.Length; i++)
            {
                pending.Push(i); // The last block is the first to be visited.
                isPending[i] = true;
                foreach (var successor in _method.Blocks[i].Terminator.Successors)
                {
                    predecessors[successor.Index].Add(i);
                }
            }

            while (pending.TryPop(out int index))
            {
                isPending[index] = false;
                var block = _method.Blocks[index];
                var live = LiveAfter(block.Terminator);
                Visit(live, Effects(block.Terminator));
                for (int i = block.Statements.Length - 1; i >= 0; i--)
                {
                    Visit(live, Effects(block.Statements[i]));
                }

                if (live.Count > _atEntry[index].Count)
                {
                    _atEntry[index] = live;
                    foreach (int predecessor in predecessors[index].Where(p => !isPending[p]))
                    {
                        isPending[predecessor] = true;
                        pending.Push(predecessor);
                    }
                }
            }
        }

        /// <summary>Moves a set of live references from the point after a statement to the one before it.</summary>
        private static void Visit(HashSet<LocalId> live, (IEnumerable<LocalId> Bound, IEnumerable<LocalId> Used, IEnumerable<LocalId> Moved) effects)
        {
            live.ExceptWith(effects.Bound);
            live.UnionWith(effects.Used);
            live.UnionWith(effects.Moved);
        }

        private HashSet<LocalId> LiveAfter(MirTerminator terminator) => [.. terminator.Successors.SelectMany(s => _atEntry[s.Index])];

        private MirBlock InsertEnds(int index, int[] edgesInto, List<LocalId>[] atStart, List<MirBlock?> blocks)
        {
            var block = _method.Blocks[index];
            var live = LiveAfter(block.Terminator);
            var effects = Effects(block.Terminator);
            Visit(live, effects);
            HashSet<LocalId> atEnd = [.. live.Except(effects.Moved)];
            atEnd.UnionWith(effects.Bound);
            var reversed = new List<MirStatement>();
            for (int i = block.Statements.Length - 1; i >= 0; i--)
            {
                var statement = block.Statements[i];
                if (statement is MirStatement.StorageDead { Local: var dead } && IsTracked(dead))
                {
                    continue; // The end of a scope does not matter.
                }

                var (bound, used, moved) = Effects(statement);
                reversed.AddRange(Ends([.. used.Concat(bound).Where(r => !live.Contains(r))]).Reverse());
                reversed.Add(statement);
                Visit(live, (bound, used, moved));
            }

            reversed.Reverse();
            return new MirBlock([.. reversed], block.Terminator switch
            {
                MirTerminator.Goto jump => new MirTerminator.Goto(Redirect(jump.Target)),
                MirTerminator.CondBranch branch => branch with { IfTrue = Redirect(branch.IfTrue), IfFalse = Redirect(branch.IfFalse) },
                MirTerminator.Call call => call with { Next = Redirect(call.Next) },
                var other => other,
            });

            BlockId Redirect(BlockId successor)
            {
                LocalId[] ended = [.. atEnd.Where(r => !_atEntry[successor.Index].Contains(r))];
                if (ended.Length == 0)
                {
                    return successor;
                }

                if (edgesInto[successor.Index] == 1)
                {
                    atStart[successor.Index] = [.. ended];
                    return successor;
                }

                blocks.Add(new MirBlock([.. Ends(ended)], new MirTerminator.Goto(successor)));
                return new BlockId(blocks.Count - 1);
            }
        }

        /// <summary>The references that were bound last end first.</summary>
        private static IEnumerable<MirStatement> Ends(IEnumerable<LocalId> references) =>
            references.Distinct().OrderByDescending(r => r.Index).Select(r => new MirStatement.StorageDead(r));

        private (IEnumerable<LocalId> Bound, IEnumerable<LocalId> Used, IEnumerable<LocalId> Moved) Effects(MirStatement statement) => statement switch
        {
            MirStatement.Assign { Destination: { IsLocal: true, Root: var bound } } assign when IsTracked(bound) => ([bound], Used(MirFacts.PlacesOf(assign.Value)), []),
            MirStatement.Split split => (new[] { split.First, split.Second }.Where(IsTracked), Used(MirFacts.PlacesOf(split)), []),
            MirStatement.StorageDead { Local: var ended } => ([], _held.TryGetValue(ended, out var reference) ? [reference] : [], []),
            _ => ([], Used(MirFacts.PlacesOf(statement)), []),
        };

        private (IEnumerable<LocalId> Bound, IEnumerable<LocalId> Used, IEnumerable<LocalId> Moved) Effects(MirTerminator terminator) => terminator is MirTerminator.Call call
            ? (call.Destination is { IsLocal: true, Root: var result } && IsTracked(result) ? [result] : [],
               Used(MirFacts.PlacesOf(terminator).Where(p => p != call.Destination || !p.IsLocal)),
               call.Arguments.OfType<MirOperand.Move>().Select(m => m.Source).Where(IsTracked))
            : ([], Used(MirFacts.PlacesOf(terminator)), []);

        private IEnumerable<LocalId> Used(IEnumerable<Place> places) => places.Select(p => p.Root).Where(IsTracked);
    }
}

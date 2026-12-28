using System.Collections.Immutable;
using SafeSharp.IR;

namespace SafeSharp.Analysis;

/// <summary>
/// Lends strings to methods that only read them, so that a call does not have to count them, see ADR-0042. Runs after all
/// diagnostics. The result is ordinary MIR, and has to pass the analyses and the verifier like the program before.
/// </summary>
public static class StringLending
{
    /// <summary>Requires a program that the analyses accept, before ownership is elaborated.</summary>
    public static MirProgram Run(MirProgram program)
    {
        // The runtime calls these with what their signatures say.
        var isFixed = new HashSet<MethodId> { program.EntryPoint };
        foreach (var method in program.Methods.Where(m => m.Trusted is not null))
        {
            isFixed.Add(method.Id);
            isFixed.Add(method.Trusted!.Target);
            if (method.Trusted is MirLockedCall { Test: { } test })
            {
                isFixed.Add(test);
            }
        }

        var lent = program.Methods.Select(m => isFixed.Contains(m.Id) ? [] : FindLent(m)).ToArray();
        return lent.All(l => l.IsEmpty)
            ? program
            : program with { Methods = [.. program.Methods.Select((m, i) => new Rewriter(m, lent[i], lent).Run())] };
    }

    /// <summary>The parameters with a string that the method neither changes nor moves.</summary>
    private static ImmutableHashSet<LocalId> FindLent(MirMethod method)
    {
        var found = method.Locals.Skip(1).Take(method.ParameterCount).Where(p => p.Type.IsText).Select(p => p.Id).ToImmutableHashSet();
        return found.IsEmpty
            ? found
            : found.Except(found.Where(p => method.Blocks.Any(b =>
                b.Statements.Any(s => s is not MirStatement.StorageDead && Changes(s, p)) || Changes(b.Terminator, p))));
    }

    /// <summary>Whether a statement can change, move, end or exclusively lend anything that starts at a local.</summary>
    private static bool Changes(MirStatement statement, LocalId root) => statement switch
    {
        MirStatement.Assign assign => assign.Destination.Root == root || Changes(assign.Value, root),
        MirStatement.Write write => Moves(write.Values, root),
        MirStatement.Check or MirStatement.WriteLineEnd => false,
        MirStatement.StorageDead dead => dead.Local == root,
        MirStatement.Drop drop => drop.Owner == root,
        MirStatement.Close close => close.Owner == root,
        MirStatement.Split split => split.Source.Root == root,
        MirStatement.Rebind rebind => rebind.Reference == root || rebind.Place.Root == root,
        MirStatement.Replace replace => replace.Destination.Root == root || Moves([replace.Value], root),
        _ => throw new InvalidOperationException($"Unexpected statement {statement.GetType().Name}."),
    };

    private static bool Changes(MirRvalue value, LocalId root) => value switch
    {
        MirRvalue.Borrow { IsExclusive: false } or MirRvalue.BorrowRange { IsExclusive: false } => false,
        MirRvalue.Borrow or MirRvalue.BorrowRange or MirRvalue.Hold or MirRvalue.Take => MirFacts.PlacesOf(value).Any(p => p.Root == root),
        MirRvalue.Wrap wrap => wrap.Source == root,
        MirRvalue.Unwrap unwrap => unwrap.Source == root,
        MirRvalue.Upcast upcast => upcast.Source == root,
        MirRvalue.Downcast downcast => downcast.Source == root,
        MirRvalue.Transfer transfer => transfer.Buffer.Root == root || Moves([transfer.Handle, transfer.Start, transfer.Count], root),
        MirRvalue.Use use => Moves([use.Operand], root),
        MirRvalue.Unary unary => Moves([unary.Operand], root),
        MirRvalue.Binary binary => Moves([binary.Left, binary.Right], root),
        MirRvalue.Convert convert => Moves([convert.Operand], root),
        MirRvalue.Construct construct => Moves(construct.Fields, root),
        MirRvalue.AllocateArray allocate => Moves([allocate.Length], root),
        MirRvalue.NewArray array => Moves(array.Elements, root),
        MirRvalue.Join join => join.Pieces.Any(p => Moves(p.Operands, root)),
        MirRvalue.Repeat repeat => Moves([repeat.Character, repeat.Count], root),
        MirRvalue.SystemCall call => Moves(call.Arguments, root),
        MirRvalue.Share or MirRvalue.LengthOf or MirRvalue.IsNull or MirRvalue.IsClass or MirRvalue.OpenFile or MirRvalue.ReadInput or MirRvalue.RandomSeed or MirRvalue.LendNull or MirRvalue.ConstSlice => false,
        _ => throw new InvalidOperationException($"Unknown rvalue {value.GetType().Name}."),
    };

    private static bool Changes(MirTerminator terminator, LocalId root) => terminator switch
    {
        MirTerminator.CondBranch branch => Moves([branch.Condition], root),
        MirTerminator.Call call => call.Destination?.Root == root || Moves(call.Arguments, root),
        _ => false,
    };

    private static bool Moves(ImmutableArray<MirOperand> operands, LocalId root) => operands.Contains(new MirOperand.Move(root));

    private sealed class Rewriter(MirMethod method, ImmutableHashSet<LocalId> lent, ImmutableHashSet<LocalId>[] lentOf)
    {
        private readonly List<MirLocal> _locals =
            [.. method.Locals.Select(l => lent.Contains(l.Id) ? l with { Type = MirType.Reference(l.Type, isExclusive: false), IsScoped = true } : l)];

        /// <summary>The blocks after calls, which end what the call was lent. They come after the blocks of the method.</summary>
        private readonly List<MirBlock> _added = [];

        public MirMethod Run()
        {
            MirBlock[] blocks = [.. method.Blocks.Select(Rewrite)];
            return method with { Locals = [.. _locals], Blocks = [.. blocks, .. _added] };
        }

        private MirBlock Rewrite(MirBlock block)
        {
            var statements = block.Statements.Select(s => (MirStatement?)Rewrite(s)).ToList();
            if (Rewrite(block.Terminator) is not MirTerminator.Call call)
            {
                return new MirBlock([.. statements.OfType<MirStatement>()], Rewrite(block.Terminator));
            }

            var ended = new List<MirStatement>();
            var arguments = call.Arguments.ToBuilder();
            for (int i = 0; i < arguments.Count; i++)
            {
                if (lentOf[call.Callee.Index].Contains(new LocalId(i + 1)))
                {
                    arguments[i] = Lend(call, arguments[i], statements, ended);
                }
            }

            call = call with { Arguments = arguments.ToImmutable() };
            if (ended.Count > 0)
            {
                _added.Add(new MirBlock([.. ended], new MirTerminator.Goto(call.Next)));
                call = call with { Next = new BlockId(method.Blocks.Length + _added.Count - 1) };
            }

            return new MirBlock([.. statements.OfType<MirStatement>()], call);
        }

        /// <param name="statements">Of the block that ends with the call. Those that are not needed become null.</param>
        /// <param name="ended">Receives what ends when the call returns.</param>
        private MirOperand.Move Lend(MirTerminator.Call call, MirOperand argument, List<MirStatement?> statements, List<MirStatement> ended)
        {
            if (argument is not MirOperand.Move { Source: var source })
            {
                source = AddTemporary(TypeOf(argument));
                statements.Add(new MirStatement.Assign(new Place(source), new MirRvalue.Use(argument), call.Span));
            }
            else if (LendShared(call, source, statements) is { } direct)
            {
                return new MirOperand.Move(direct);
            }

            var reference = AddTemporary(MirType.Reference(_locals[source.Index].Type, isExclusive: false));
            statements.Add(new MirStatement.Assign(new Place(reference), new MirRvalue.Borrow(new Place(source), IsExclusive: false), call.Span));
            ended.Add(new MirStatement.StorageDead(source));
            return new MirOperand.Move(reference);
        }

        /// <summary>
        /// Lends the place itself if the argument is a new share of it that this block made only for the call, and nothing until
        /// the end of the call can change the place.
        /// </summary>
        private LocalId? LendShared(MirTerminator.Call call, LocalId source, List<MirStatement?> statements)
        {
            int made = FindOnlyUse(statements, source, statements.Count);
            int wrapped = -1;
            if (made >= 0 && statements[made] is MirStatement.Assign { Value: MirRvalue.Wrap { Source: var inner } })
            {
                wrapped = made;
                made = FindOnlyUse(statements, inner, wrapped);
            }

            if (made < 0 || statements[made] is not MirStatement.Assign { Value: MirRvalue.Share { Place: var place } } share)
            {
                return null;
            }

            // The string is in a variable that this block can change under another name, and the loan would keep it borrowed.
            if (_locals[place.Root.Index] is { Type.IsReference: true, Kind: not MirLocalKind.Parameter })
            {
                return null;
            }

            foreach (var local in place.Indexes.Append(place.Root))
            {
                if (Changes(call, local) || statements.Skip(made + 1).Any(s => s is not null && Changes(s, local)))
                {
                    return null;
                }
            }

            var reference = AddTemporary(MirType.Reference(_locals[source.Index].Type, isExclusive: false));
            statements[made] = share with { Destination = new Place(reference), Value = new MirRvalue.Borrow(place, IsExclusive: false, IsWidened: wrapped >= 0) };
            if (wrapped >= 0)
            {
                statements[wrapped] = null;
            }

            return reference;
        }

        /// <summary>Where a temporary gets its value, if no other statement before the end uses it. Otherwise -1.</summary>
        private int FindOnlyUse(List<MirStatement?> statements, LocalId temporary, int end)
        {
            if (_locals[temporary.Index].Kind != MirLocalKind.Temporary)
            {
                return -1;
            }

            for (int i = end - 1; i >= 0; i--)
            {
                if (statements[i] is MirStatement.Assign assign && assign.Destination == new Place(temporary))
                {
                    return i;
                }

                if (statements[i] is { } statement && (Changes(statement, temporary) || MirFacts.PlacesOf(statement).Any(p => p.Root == temporary)))
                {
                    return -1;
                }
            }

            return -1;
        }

        private LocalId AddTemporary(MirType type)
        {
            var id = new LocalId(_locals.Count);
            _locals.Add(new MirLocal(id, type, MirLocalKind.Temporary, null));
            return id;
        }

        private static MirType TypeOf(MirOperand argument) => argument switch
        {
            MirOperand.ConstString or MirOperand.LineEnd => MirType.String,
            MirOperand.ConstNull constant => constant.Type,
            _ => throw new InvalidOperationException($"Unexpected argument {argument.GetType().Name} for a string."),
        };

        private Place Rewrite(Place place) => lent.Contains(place.Root)
            ? new Place(place.Root, [MirProjection.Referent.Instance, .. place.Path])
            : place;

        private MirOperand Rewrite(MirOperand operand) => operand is MirOperand.Copy copy ? new MirOperand.Copy(Rewrite(copy.Place)) : operand;

        private ImmutableArray<MirOperand> Rewrite(ImmutableArray<MirOperand> operands) => [.. operands.Select(Rewrite)];

        private MirStatement Rewrite(MirStatement statement) => statement switch
        {
            _ when lent.IsEmpty => statement,
            MirStatement.Assign assign => assign with { Value = Rewrite(assign.Value) },
            MirStatement.Replace replace => replace with { Value = Rewrite(replace.Value) },
            MirStatement.Check check => check with { Place = Rewrite(check.Place) },
            MirStatement.Write write => write with { Values = Rewrite(write.Values) },
            MirStatement.Split split => split with { Position = Rewrite(split.Position) },
            _ => statement, // These cannot use a string that is only read.
        };

        private MirRvalue Rewrite(MirRvalue value) => value switch
        {
            MirRvalue.Use use => new MirRvalue.Use(Rewrite(use.Operand)),
            MirRvalue.Share share => new MirRvalue.Share(Rewrite(share.Place)),
            MirRvalue.LengthOf length => new MirRvalue.LengthOf(Rewrite(length.Place)),
            MirRvalue.IsNull test => new MirRvalue.IsNull(Rewrite(test.Place)),
            MirRvalue.IsClass test => test with { Place = Rewrite(test.Place) },
            MirRvalue.Borrow borrow => borrow with { Place = Rewrite(borrow.Place) },
            MirRvalue.BorrowRange range => range with
            {
                Source = Rewrite(range.Source),
                Start = range.Start is { } start ? Rewrite(start) : null,
                Length = range.Length is { } length ? Rewrite(length) : null,
            },
            MirRvalue.Unary unary => unary with { Operand = Rewrite(unary.Operand) },
            MirRvalue.Binary binary => binary with { Left = Rewrite(binary.Left), Right = Rewrite(binary.Right) },
            MirRvalue.Convert convert => convert with { Operand = Rewrite(convert.Operand) },
            MirRvalue.Construct construct => construct with { Fields = Rewrite(construct.Fields) },
            MirRvalue.AllocateArray allocate => allocate with { Length = Rewrite(allocate.Length) },
            MirRvalue.NewArray array => array with { Elements = Rewrite(array.Elements) },
            MirRvalue.Repeat repeat => new MirRvalue.Repeat(Rewrite(repeat.Character), Rewrite(repeat.Count)),
            MirRvalue.SystemCall call => call with { Arguments = Rewrite(call.Arguments) },
            MirRvalue.Transfer transfer => transfer with { Handle = Rewrite(transfer.Handle), Start = Rewrite(transfer.Start), Count = Rewrite(transfer.Count) },
            MirRvalue.Join join => new MirRvalue.Join([.. join.Pieces.Select(Rewrite)]),
            _ => value, // These cannot use a string that is only read.
        };

        private MirPiece Rewrite(MirPiece piece) => piece switch
        {
            MirPiece.Value value => new MirPiece.Value(Rewrite(value.Operand)),
            MirPiece.Slice slice => new MirPiece.Slice(Rewrite(slice.Source), Rewrite(slice.Start), Rewrite(slice.Length)),
            _ => piece, // Characters of an array.
        };

        private MirTerminator Rewrite(MirTerminator terminator) => terminator switch
        {
            _ when lent.IsEmpty => terminator,
            MirTerminator.CondBranch branch => branch with { Condition = Rewrite(branch.Condition) },
            MirTerminator.Call call => call with { Arguments = Rewrite(call.Arguments) },
            _ => terminator,
        };
    }
}

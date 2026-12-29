using System.Collections.Immutable;
using System.Globalization;
using System.Text;

namespace SafeSharp.IR;

/// <summary>
/// The format that MIR is exchanged in with the middle end written in SafeSharp (ADR-0041): a line with the version, and then
/// one number on each line. A change of the format changes the version, <see cref="Writer"/>, <see cref="Reader"/>, and the
/// reader in examples/self-hosting.
/// </summary>
public static class MirFile
{
    private const string Header = "safesharp-mir 2\n";

    /// <summary>How deep a type in a file can be nested.</summary>
    private const int MaxTypeDepth = 200;

    public static string Write(MirProgram program)
    {
        var writer = new Writer();
        writer.Program(program);
        return writer.Text.ToString();
    }

    /// <returns>Null if the text is malformed. What it returns can still be wrong MIR, which <see cref="MirVerifier"/> finds.</returns>
    public static MirProgram? Read(string text)
    {
        if (!text.StartsWith(Header, StringComparison.Ordinal))
        {
            return null;
        }

        try
        {
            var reader = new Reader(text, Header.Length);
            var program = reader.Program();
            return reader.IsAtEnd ? program : null;
        }
        catch (FormatException)
        {
            return null;
        }
    }

    private sealed class Writer
    {
        private readonly Dictionary<string, int> _strings = new(StringComparer.Ordinal);
        private readonly Dictionary<MirType, int> _types = [];

        public StringBuilder Text { get; } = new(Header);

        public void Program(MirProgram program)
        {
            List(program.Classes, Class);
            List(program.Methods, Method);
            Number(program.EntryPoint.Index);
            List(program.Files, f =>
            {
                String(f.Path);
                String(f.Name);
            });
        }

        private void Number(long value) => Text.Append(CultureInfo.InvariantCulture, $"{value}\n");

        private void Flag(bool value) => Number(value ? 1 : 0);

        private void List<T>(ImmutableArray<T> items, Action<T> write)
        {
            Number(items.Length);
            foreach (var item in items)
            {
                write(item);
            }
        }

        private void String(string value)
        {
            if (_strings.TryGetValue(value, out int known))
            {
                Number(known);
                return;
            }

            Number(0);
            Number(value.Length);
            foreach (char unit in value)
            {
                Number(unit);
            }

            _strings.Add(value, _strings.Count + 1);
        }

        private void Optional(string? value)
        {
            Flag(value is not null);
            if (value is not null)
            {
                String(value);
            }
        }

        private void Type(MirType type)
        {
            if (_types.TryGetValue(type, out int known))
            {
                Number(known);
                return;
            }

            Number(0);
            Number((int)type.Kind);
            Number(type.Class.Index);
            Flag(type.IsLent);
            Flag(type.Element is not null);
            if (type.Element is { } element)
            {
                Type(element);
            }

            _types.Add(type, _types.Count + 1);
        }

        private void Span(SourceSpan? span)
        {
            Flag(span is not null);
            if (span is not null)
            {
                String(span.File);
                Number(span.StartLine);
                Number(span.StartColumn);
                Number(span.EndLine);
                Number(span.EndColumn);
            }
        }

        private void Class(MirClass type)
        {
            Number(type.Id.Index);
            String(type.Name);
            Flag(type.IsStruct);
            Optional(type.TypeParameter);
            Flag(type.IsResource);
            Flag(type.IsLock);
            Flag(type.CanBeShared);
            Flag(type.IsDisposable);
            Flag(type.IsShared);
            Flag(type.IsThread);
            Flag(type.IsInterface);
            if (type.Implementers is { } implementers)
            {
                List(implementers, i => Number(i.Index));
            }

            List(type.Fields, f =>
            {
                String(f.Name);
                Type(f.Type);
            });
        }

        private void Method(MirMethod method)
        {
            Number(method.Id.Index);
            String(method.Name);
            Type(method.ReturnType);
            Number(method.ParameterCount);
            Flag(method.IsOfLibrary);
            List(method.Locals, l =>
            {
                Number(l.Id.Index);
                Type(l.Type);
                Number((int)l.Kind);
                Optional(l.Name);
                Flag(l.IsScoped);
            });
            switch (method.Trusted)
            {
                case null:
                    Number(0);
                    break;
                case MirParallelCall parallel:
                    Number(1);
                    Number(parallel.Target.Index);
                    break;
                case MirLockedCall locked:
                    Number(locked.Test is null ? 2 : 3);
                    Number(locked.Target.Index);
                    if (locked.Test is { } test)
                    {
                        Number(test.Index);
                    }

                    break;
                case MirStartedCall started:
                    Number(4);
                    Number(started.Target.Index);
                    break;
                default:
                    throw new InvalidOperationException($"Unknown trusted body {method.Trusted}.");
            }

            List(method.Blocks, b =>
            {
                List(b.Statements, Statement);
                Terminator(b.Terminator);
            });
        }

        private void Place(Place place)
        {
            Number(place.Root.Index);
            List(place.Path, projection =>
            {
                switch (projection)
                {
                    case MirProjection.Referent:
                        Number(0);
                        break;
                    case MirProjection.Field field:
                        Number(1);
                        Number(field.Id.Index);
                        break;
                    case MirProjection.Index index:
                        Number(2);
                        Number(index.Local.Index);
                        break;
                    case MirProjection.NonNull nonNull:
                        Number(3);
                        Flag(nonNull.IsAsserted);
                        Flag(nonNull.IsReferenced);
                        Flag(nonNull.IsTrusted);
                        break;
                    case MirProjection.As { Class: var type }:
                        Number(4);
                        Number(type.Index);
                        break;
                    default:
                        throw new InvalidOperationException($"Unknown projection {projection}.");
                }
            });
        }

        private void Operand(MirOperand operand)
        {
            switch (operand)
            {
                case MirOperand.Copy copy:
                    Number(0);
                    Place(copy.Place);
                    break;
                case MirOperand.Move move:
                    Number(1);
                    Number(move.Source.Index);
                    break;
                case MirOperand.ConstInteger constant:
                    Number(2);
                    Type(constant.Type);
                    Number(constant.Value);
                    break;
                case MirOperand.ConstFloating constant:
                    Number(3);
                    Type(constant.Type);
                    Number(BitConverter.DoubleToInt64Bits(constant.Value));
                    break;
                case MirOperand.ConstBool constant:
                    Number(4);
                    Flag(constant.Value);
                    break;
                case MirOperand.ConstString constant:
                    Number(5);
                    String(constant.Value);
                    break;
                case MirOperand.LineEnd:
                    Number(6);
                    break;
                case MirOperand.ConstZero zero:
                    Number(7);
                    Type(zero.Type);
                    break;
                case MirOperand.ConstNull none:
                    Number(8);
                    Type(none.Type);
                    break;
                default:
                    throw new InvalidOperationException($"Unknown operand {operand}.");
            }
        }

        private void Optional(MirOperand? operand)
        {
            Flag(operand is not null);
            if (operand is not null)
            {
                Operand(operand);
            }
        }

        private void Piece(MirPiece piece)
        {
            switch (piece)
            {
                case MirPiece.Value value:
                    Number(0);
                    Operand(value.Operand);
                    break;
                case MirPiece.Elements elements:
                    Number(1);
                    Place(elements.Array);
                    break;
                case MirPiece.Slice slice:
                    Number(2);
                    Place(slice.Source);
                    Operand(slice.Start);
                    Operand(slice.Length);
                    break;
                default:
                    throw new InvalidOperationException($"Unknown piece {piece}.");
            }
        }

        private void Rvalue(MirRvalue value)
        {
            switch (value)
            {
                case MirRvalue.Use use:
                    Number(0);
                    Operand(use.Operand);
                    break;
                case MirRvalue.Share share:
                    Number(1);
                    Place(share.Place);
                    break;
                case MirRvalue.Join join:
                    Number(2);
                    List(join.Pieces, Piece);
                    break;
                case MirRvalue.Repeat repeat:
                    Number(3);
                    Operand(repeat.Character);
                    Operand(repeat.Count);
                    break;
                case MirRvalue.Binary binary:
                    Number(4);
                    Number((int)binary.Operator);
                    Operand(binary.Left);
                    Operand(binary.Right);
                    break;
                case MirRvalue.Unary unary:
                    Number(5);
                    Number((int)unary.Operator);
                    Operand(unary.Operand);
                    break;
                case MirRvalue.Convert convert:
                    Number(6);
                    Operand(convert.Operand);
                    Type(convert.Type);
                    Flag(convert.IsChecked);
                    break;
                case MirRvalue.Construct construct:
                    Number(7);
                    Number(construct.Class.Index);
                    List(construct.Fields, Operand);
                    break;
                case MirRvalue.AllocateArray allocate:
                    Number(8);
                    Type(allocate.Element);
                    Operand(allocate.Length);
                    break;
                case MirRvalue.NewArray array:
                    Number(9);
                    Type(array.Element);
                    List(array.Elements, Operand);
                    break;
                case MirRvalue.LengthOf length:
                    Number(10);
                    Place(length.Place);
                    break;
                case MirRvalue.Borrow borrow:
                    Number(11);
                    Place(borrow.Place);
                    Flag(borrow.IsExclusive);
                    Flag(borrow.IsWidened);
                    Flag(borrow.IsLent);
                    Flag(borrow.Interface is not null);
                    if (borrow.Interface is { } seen)
                    {
                        Number(seen.Index);
                    }

                    break;
                case MirRvalue.LendNull lend:
                    Number(12);
                    Type(lend.Referent);
                    Flag(lend.IsExclusive);
                    break;
                case MirRvalue.Hold hold:
                    Number(13);
                    Place(hold.Place);
                    break;
                case MirRvalue.Take take:
                    Number(14);
                    Place(take.Place);
                    break;
                case MirRvalue.IsNull test:
                    Number(15);
                    Place(test.Place);
                    break;
                case MirRvalue.Wrap wrap:
                    Number(16);
                    Number(wrap.Source.Index);
                    break;
                case MirRvalue.Unwrap unwrap:
                    Number(17);
                    Number(unwrap.Source.Index);
                    Flag(unwrap.IsTrusted);
                    break;
                case MirRvalue.ReadInput read:
                    Number(18);
                    Flag(read.IsPeek);
                    break;
                case MirRvalue.RandomSeed:
                    Number(19);
                    break;
                case MirRvalue.OpenFile open:
                    Number(20);
                    Place(open.Path);
                    Flag(open.IsNew);
                    break;
                case MirRvalue.SystemCall call:
                    Number(21);
                    Number((int)call.Function);
                    List(call.Arguments, Operand);
                    break;
                case MirRvalue.Transfer transfer:
                    Number(22);
                    Operand(transfer.Handle);
                    Place(transfer.Buffer);
                    Operand(transfer.Start);
                    Operand(transfer.Count);
                    Flag(transfer.IsWrite);
                    break;
                case MirRvalue.IsClass test:
                    Number(23);
                    Place(test.Place);
                    Number(test.Class.Index);
                    break;
                case MirRvalue.Upcast upcast:
                    Number(24);
                    Number(upcast.Source.Index);
                    Number(upcast.Interface.Index);
                    break;
                case MirRvalue.Downcast downcast:
                    Number(25);
                    Number(downcast.Source.Index);
                    Number(downcast.Class.Index);
                    break;
                case MirRvalue.BorrowRange range:
                    Number(26);
                    Place(range.Source);
                    Optional(range.Start);
                    Optional(range.Length);
                    Flag(range.IsExclusive);
                    break;
                case MirRvalue.ConstSlice constant:
                    Number(27);
                    Type(constant.Element);
                    List(constant.Elements, Operand);
                    Flag(constant.IsExclusive);
                    break;
                default:
                    throw new InvalidOperationException($"Unknown rvalue {value}.");
            }
        }

        private void Statement(MirStatement statement)
        {
            switch (statement)
            {
                case MirStatement.Assign assign:
                    Number(0);
                    Place(assign.Destination);
                    Rvalue(assign.Value);
                    Span(assign.Span);
                    break;
                case MirStatement.Replace replace:
                    Number(1);
                    Place(replace.Destination);
                    Operand(replace.Value);
                    Span(replace.Span);
                    break;
                case MirStatement.Check check:
                    Number(2);
                    Place(check.Place);
                    Span(check.Span);
                    break;
                case MirStatement.Rebind rebind:
                    Number(3);
                    Number(rebind.Reference.Index);
                    Place(rebind.Place);
                    Span(rebind.Span);
                    break;
                case MirStatement.Write write:
                    Number(4);
                    List(write.Values, Operand);
                    Flag(write.IsError);
                    break;
                case MirStatement.WriteLineEnd end:
                    Number(5);
                    Flag(end.IsError);
                    break;
                case MirStatement.StorageDead dead:
                    Number(6);
                    Number(dead.Local.Index);
                    break;
                case MirStatement.Drop drop:
                    Number(7);
                    Number(drop.Owner.Index);
                    break;
                case MirStatement.Close close:
                    Number(8);
                    Number(close.Owner.Index);
                    Span(close.Span);
                    break;
                case MirStatement.Split split:
                    Number(9);
                    Number(split.First.Index);
                    Number(split.Second.Index);
                    Place(split.Source);
                    Operand(split.Position);
                    Span(split.Span);
                    break;
                default:
                    throw new InvalidOperationException($"Unknown statement {statement}.");
            }
        }

        private void Terminator(MirTerminator terminator)
        {
            switch (terminator)
            {
                case MirTerminator.Goto next:
                    Number(0);
                    Number(next.Target.Index);
                    break;
                case MirTerminator.CondBranch branch:
                    Number(1);
                    Operand(branch.Condition);
                    Number(branch.IfTrue.Index);
                    Number(branch.IfFalse.Index);
                    break;
                case MirTerminator.Call call:
                    Number(2);
                    Number(call.Callee.Index);
                    List(call.Arguments, Operand);
                    Flag(call.Destination is not null);
                    if (call.Destination is { } destination)
                    {
                        Place(destination);
                    }

                    Number(call.Next.Index);
                    Span(call.Span);
                    break;
                case MirTerminator.Return:
                    Number(3);
                    break;
                case MirTerminator.Fail fail:
                    Number(4);
                    Number((int)fail.Reason);
                    Span(fail.Span);
                    break;
                default:
                    throw new InvalidOperationException($"Unknown terminator {terminator}.");
            }
        }
    }

    private sealed class Reader(string text, int position)
    {
        private readonly List<string> _strings = [];
        private readonly HashSet<string> _knownStrings = new(StringComparer.Ordinal);
        private readonly List<MirType> _types = [];
        private readonly HashSet<MirType> _knownTypes = [];

        public bool IsAtEnd => position == text.Length;

        public MirProgram Program() => new(List(Class), List(Method), new(Int32()))
        {
            Files = List(() => new MirSourceFile(String(), String())),
        };

        private static FormatException Malformed() => new("The MIR file is malformed.");

        private long Number()
        {
            int end = text.IndexOf('\n', position);
            var digits = end < 0 ? throw Malformed() : text.AsSpan(position, end - position);
            // 'TryParse' ignores characters with the number 0 at the end.
            bool isCanonical = !digits.Contains('\0') && (digits is "0" or [>= '1' and <= '9', ..] or ['-', >= '1' and <= '9', ..]);
            if (!isCanonical || !long.TryParse(digits, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out long value))
            {
                throw Malformed();
            }

            position = end + 1;
            return value;
        }

        private int Int32() => Number() is var value && value is >= int.MinValue and <= int.MaxValue ? (int)value : throw Malformed();

        private int Below(int limit) => Int32() is var value && value >= 0 && value < limit ? value : throw Malformed();

        private bool Flag() => Below(2) == 1;

        private T Enum<T>()
            where T : struct, Enum
        {
            var value = (T)(object)Int32();
            return System.Enum.IsDefined(value) ? value : throw Malformed();
        }

        private ImmutableArray<T> List<T>(Func<T> read)
        {
            // Every item has at least one line, so a count that is too high ends at the end of the text.
            int count = Below(int.MaxValue);
            var items = ImmutableArray.CreateBuilder<T>();
            for (int i = 0; i < count; i++)
            {
                items.Add(read());
            }

            return items.ToImmutable();
        }

        private string String()
        {
            int known = Below(_strings.Count + 1);
            if (known > 0)
            {
                return _strings[known - 1];
            }

            string value = string.Concat(List(() => (char)Below(char.MaxValue + 1)));
            _strings.Add(_knownStrings.Add(value) ? value : throw Malformed());
            return value;
        }

        private string? Optional() => Flag() ? String() : null;

        private MirType Type() => Type(0);

        private MirType Type(int depth)
        {
            int known = Below(_types.Count + 1);
            if (known > 0)
            {
                return _types[known - 1];
            }

            if (depth == MaxTypeDepth)
            {
                throw Malformed();
            }

            var kind = Enum<MirTypeKind>();
            var id = new ClassId(Int32());
            bool isLent = Flag();
            var type = new MirType(kind, id, Flag() ? Type(depth + 1) : null, isLent);
            _types.Add(_knownTypes.Add(type) ? type : throw Malformed());
            return type;
        }

        private SourceSpan? Span() => Flag() ? new(String(), Int32(), Int32(), Int32(), Int32()) : null;

        private MirClass Class()
        {
            var id = new ClassId(Int32());
            string name = String();
            bool isStruct = Flag();
            string? typeParameter = Optional();
            bool isResource = Flag();
            bool isLock = Flag();
            bool canBeShared = Flag();
            bool isDisposable = Flag();
            bool isShared = Flag();
            bool isThread = Flag();
            ImmutableArray<ClassId>? implementers = Flag() ? List(() => new ClassId(Int32())) : null;
            return new(id, name, List(() => new MirField(String(), Type())), isStruct, typeParameter, isResource, isLock, canBeShared, isDisposable, isShared, isThread, implementers);
        }

        private MirMethod Method()
        {
            var id = new MethodId(Int32());
            string name = String();
            var returnType = Type();
            int parameters = Int32();
            bool isOfLibrary = Flag();
            var locals = List(() => new MirLocal(Local(), Type(), Enum<MirLocalKind>(), Optional(), Flag()));
            MirTrustedBody? trusted = Below(5) switch
            {
                0 => null,
                1 => new MirParallelCall(new(Int32())),
                2 => new MirLockedCall(new(Int32())),
                3 => new MirLockedCall(new(Int32()), new MethodId(Int32())),
                _ => new MirStartedCall(new(Int32())),
            };
            return new(id, name, returnType, parameters, locals, List(() => new MirBlock(List(Statement), Terminator())), trusted)
            {
                IsOfLibrary = isOfLibrary,
            };
        }

        private LocalId Local() => new(Int32());

        private BlockId Block() => new(Int32());

        private Place Place() => new(Local(), List<MirProjection>(() => Below(5) switch
        {
            0 => MirProjection.Referent.Instance,
            1 => new MirProjection.Field(new(Int32())),
            2 => new MirProjection.Index(Local()),
            3 => new MirProjection.NonNull(Flag(), Flag(), Flag()),
            _ => new MirProjection.As(new(Int32())),
        }));

        private MirOperand Operand() => Below(9) switch
        {
            0 => new MirOperand.Copy(Place()),
            1 => new MirOperand.Move(Local()),
            2 => new MirOperand.ConstInteger(Type(), Number()),
            3 => new MirOperand.ConstFloating(Type(), BitConverter.Int64BitsToDouble(Number())),
            4 => new MirOperand.ConstBool(Flag()),
            5 => new MirOperand.ConstString(String()),
            6 => new MirOperand.LineEnd(),
            7 => new MirOperand.ConstZero(Type()),
            _ => new MirOperand.ConstNull(Type()),
        };

        private MirOperand? OptionalOperand() => Flag() ? Operand() : null;

        private MirPiece Piece() => Below(3) switch
        {
            0 => new MirPiece.Value(Operand()),
            1 => new MirPiece.Elements(Place()),
            _ => new MirPiece.Slice(Place(), Operand(), Operand()),
        };

        private MirRvalue Rvalue() => Below(28) switch
        {
            0 => new MirRvalue.Use(Operand()),
            1 => new MirRvalue.Share(Place()),
            2 => new MirRvalue.Join(List(Piece)),
            3 => new MirRvalue.Repeat(Operand(), Operand()),
            4 => new MirRvalue.Binary(Enum<MirBinaryOperator>(), Operand(), Operand()),
            5 => new MirRvalue.Unary(Enum<MirUnaryOperator>(), Operand()),
            6 => new MirRvalue.Convert(Operand(), Type(), Flag()),
            7 => new MirRvalue.Construct(new(Int32()), List(Operand)),
            8 => new MirRvalue.AllocateArray(Type(), Operand()),
            9 => new MirRvalue.NewArray(Type(), List(Operand)),
            10 => new MirRvalue.LengthOf(Place()),
            11 => new MirRvalue.Borrow(Place(), Flag(), Flag(), Flag(), Flag() ? new ClassId(Int32()) : null),
            12 => new MirRvalue.LendNull(Type(), Flag()),
            13 => new MirRvalue.Hold(Place()),
            14 => new MirRvalue.Take(Place()),
            15 => new MirRvalue.IsNull(Place()),
            16 => new MirRvalue.Wrap(Local()),
            17 => new MirRvalue.Unwrap(Local(), Flag()),
            18 => new MirRvalue.ReadInput(Flag()),
            19 => new MirRvalue.RandomSeed(),
            20 => new MirRvalue.OpenFile(Place(), Flag()),
            21 => new MirRvalue.SystemCall(Enum<MirSystemFunction>(), List(Operand)),
            22 => new MirRvalue.Transfer(Operand(), Place(), Operand(), Operand(), Flag()),
            23 => new MirRvalue.IsClass(Place(), new(Int32())),
            24 => new MirRvalue.Upcast(Local(), new(Int32())),
            25 => new MirRvalue.Downcast(Local(), new(Int32())),
            26 => new MirRvalue.BorrowRange(Place(), OptionalOperand(), OptionalOperand(), Flag()),
            _ => new MirRvalue.ConstSlice(Type(), List(Operand), Flag()),
        };

        private MirStatement Statement() => Below(10) switch
        {
            0 => new MirStatement.Assign(Place(), Rvalue(), Span()),
            1 => new MirStatement.Replace(Place(), Operand(), Span()),
            2 => new MirStatement.Check(Place(), Span()),
            3 => new MirStatement.Rebind(Local(), Place(), Span()),
            4 => new MirStatement.Write(List(Operand)) { IsError = Flag() },
            5 => new MirStatement.WriteLineEnd { IsError = Flag() },
            6 => new MirStatement.StorageDead(Local()),
            7 => new MirStatement.Drop(Local()),
            8 => new MirStatement.Close(Local(), Span()),
            _ => new MirStatement.Split(Local(), Local(), Place(), Operand(), Span()),
        };

        private MirTerminator Terminator() => Below(5) switch
        {
            0 => new MirTerminator.Goto(Block()),
            1 => new MirTerminator.CondBranch(Operand(), Block(), Block()),
            2 => new MirTerminator.Call(new(Int32()), List(Operand), Flag() ? Place() : null, Block(), Span()),
            3 => new MirTerminator.Return(),
            _ => new MirTerminator.Fail(Enum<MirFailure>()) { Span = Span() },
        };
    }
}

using System.Collections.Generic;
using System.Text;

namespace SafeSharp.MiddleEnd;

// Reads what MirFile.Write of the compiler has written (ADR-0041). The program has a meaning only if the input has not failed.
internal sealed class MirReader
{
    public const string Version = "safesharp-mir 2";
    private const int MaxTypeDepth = 200;

    private readonly Stack<Mir> _program = new();
    private readonly Dictionary<string, int> _strings = new();

    // The numbers that the types of the file have in the program, and the same as a set.
    private readonly List<int> _types = new();
    private readonly HashSet<int> _knownTypes = new();
    private Input _input;

    public MirReader(Input input)
    {
        _input = input;
        _program.Push(new Mir());
    }

    private Mir Program => _program.Peek();

    public Mir Give() => _program.Pop();

    // What follows the program, or an input that has failed.
    public Input Rest => _input;

    public void Read()
    {
        _input.Expect(Version);
        int classes = Count();
        for (int i = 0; i < classes && !_input.HasFailed; i++)
        {
            ReadClass();
        }

        int methods = Count();
        for (int i = 0; i < methods && !_input.HasFailed; i++)
        {
            ReadMethod();
        }

        int entryPoint = _input.ReadInt();
        Program.EntryPoint = entryPoint;
        int files = Count();
        for (int i = 0; i < files && !_input.HasFailed; i++)
        {
            int path = ReadString();
            int name = ReadString();
            Program.Files.Add(new SourceFile { Path = path, Name = name });
        }
    }

    // Nothing is created for a count, so one that is too high ends at the end of the input.
    private int Count() => _input.ReadBelow(int.MaxValue);

    private int ReadString()
    {
        int known = _input.ReadBelow(Program.Strings.Count + 1);
        if (known > 0)
        {
            return known - 1;
        }

        int length = Count();
        var text = new StringBuilder();
        for (int i = 0; i < length && !_input.HasFailed; i++)
        {
            text.Append((char)_input.ReadBelow(char.MaxValue + 1));
        }

        string value = text.ToString();
        if (!_strings.TryAdd(value, Program.Strings.Count))
        {
            _input.Fail();
        }

        Program.Strings.Add(value);
        return Program.Strings.Count - 1;
    }

    private int ReadOptionalString() => _input.ReadBool() ? ReadString() : -1;

    private int ReadType(int depth)
    {
        int known = _input.ReadBelow(_types.Count + 1);
        if (known > 0)
        {
            return _types[known - 1];
        }

        if (depth == MaxTypeDepth)
        {
            _input.Fail();
        }

        var type = new TypeInfo { Kind = (TypeKind)_input.ReadBelow(Kinds.Types), Class = _input.ReadInt() };
        type.IsLent = _input.ReadBool();
        type.Element = _input.ReadBool() ? ReadType(depth + 1) : -1;
        int id = Program.Intern(type);
        if (!_knownTypes.Add(id))
        {
            _input.Fail();
        }

        _types.Add(id);
        return id;
    }

    private int ReadType() => ReadType(0);

    private int ReadSpan()
    {
        if (!_input.ReadBool())
        {
            return -1;
        }

        var span = new Span { File = ReadString(), StartLine = _input.ReadInt(), StartColumn = _input.ReadInt() };
        span.EndLine = _input.ReadInt();
        span.EndColumn = _input.ReadInt();
        Program.Spans.Add(span);
        return Program.Spans.Count - 1;
    }

    private void ReadClass()
    {
        var type = new ClassInfo { Id = _input.ReadInt(), Name = ReadString(), IsStruct = _input.ReadBool() };
        type.TypeParameter = ReadOptionalString();
        type.IsResource = _input.ReadBool();
        type.IsLock = _input.ReadBool();
        type.CanBeShared = _input.ReadBool();
        type.IsDisposable = _input.ReadBool();
        type.IsShared = _input.ReadBool();
        type.IsThread = _input.ReadBool();
        type.IsInterface = _input.ReadBool();
        type.FirstImplementer = Program.Implementers.Count;
        type.ImplementerCount = type.IsInterface ? Count() : 0;
        for (int i = 0; i < type.ImplementerCount && !_input.HasFailed; i++)
        {
            int implementer = _input.ReadInt();
            Program.Implementers.Add(implementer);
            Program.TypeOfClass(TypeKind.Owner, implementer);
        }

        type.FirstField = Program.Fields.Count;
        type.FieldCount = Count();
        for (int i = 0; i < type.FieldCount && !_input.HasFailed; i++)
        {
            var field = new FieldInfo { Name = ReadString(), Type = ReadType() };
            Program.Fields.Add(field);
        }

        Program.Classes.Add(type);
    }

    private void ReadMethod()
    {
        var method = new MethodInfo { Id = _input.ReadInt(), Name = ReadString(), ReturnType = ReadType(), ParameterCount = _input.ReadInt(), IsOfLibrary = _input.ReadBool() };
        method.FirstLocal = Program.Locals.Count;
        method.LocalCount = Count();
        for (int i = 0; i < method.LocalCount && !_input.HasFailed; i++)
        {
            var local = new LocalInfo { Id = _input.ReadInt(), Type = ReadType(), Kind = (LocalKind)_input.ReadBelow(Kinds.Locals) };
            local.Name = ReadOptionalString();
            local.IsScoped = _input.ReadBool();
            Program.Locals.Add(local);
        }

        method.Trusted = (TrustedKind)_input.ReadBelow(Kinds.Trusted);
        method.Target = method.Trusted == TrustedKind.None ? -1 : _input.ReadInt();
        method.Test = method.Trusted == TrustedKind.LockedWithTest ? _input.ReadInt() : -1;
        method.FirstBlock = Program.Blocks.Count;
        method.BlockCount = Count();
        for (int i = 0; i < method.BlockCount && !_input.HasFailed; i++)
        {
            ReadBlock();
        }

        Program.Methods.Add(method);
    }

    private void ReadBlock()
    {
        int first = Program.Statements.Count;
        int count = Count();
        for (int i = 0; i < count && !_input.HasFailed; i++)
        {
            ReadStatement();
        }

        var block = new Block { FirstStatement = first, StatementCount = count, Kind = (TerminatorKind)_input.ReadBelow(Kinds.Terminators), Span = -1 };
        block.FirstOperand = Program.Operands.Count;
        switch (block.Kind)
        {
            case TerminatorKind.Goto:
                block.Next = _input.ReadInt();
                break;
            case TerminatorKind.CondBranch:
                block.OperandCount = ReadOperands(1);
                block.Next = _input.ReadInt();
                block.Otherwise = _input.ReadInt();
                break;
            case TerminatorKind.Call:
                block.Callee = _input.ReadInt();
                block.OperandCount = ReadOperands(Count());
                block.HasDestination = _input.ReadBool();
                if (block.HasDestination)
                {
                    block.Destination = ReadPlace();
                }

                block.Next = _input.ReadInt();
                block.Span = ReadSpan();
                break;
            case TerminatorKind.Return:
                break;
            case TerminatorKind.Fail:
                block.Failure = (Failure)_input.ReadBelow(Kinds.Failures);
                block.Span = ReadSpan();
                break;
        }

        Program.Blocks.Add(block);
    }

    private void ReadStatement()
    {
        var statement = new Statement { Kind = (StatementKind)_input.ReadBelow(Kinds.Statements), Span = -1 };
        switch (statement.Kind)
        {
            case StatementKind.Assign:
                statement.Place = ReadPlace();
                statement.Value = ReadRvalue();
                statement.Span = ReadSpan();
                break;
            case StatementKind.Replace:
                statement.Place = ReadPlace();
                statement.Value.FirstOperand = Program.Operands.Count;
                statement.Value.OperandCount = ReadOperands(1);
                statement.Span = ReadSpan();
                break;
            case StatementKind.Check:
                statement.Place = ReadPlace();
                statement.Span = ReadSpan();
                break;
            case StatementKind.Rebind:
                statement.Local = _input.ReadInt();
                statement.Place = ReadPlace();
                statement.Span = ReadSpan();
                break;
            case StatementKind.Write:
                statement.Value.FirstOperand = Program.Operands.Count;
                statement.Value.OperandCount = ReadOperands(Count());
                statement.Value.Flag = _input.ReadBool();
                break;
            case StatementKind.WriteLineEnd:
                statement.Value.Flag = _input.ReadBool();
                break;
            case StatementKind.StorageDead:
            case StatementKind.Drop:
                statement.Local = _input.ReadInt();
                break;
            case StatementKind.Close:
                statement.Local = _input.ReadInt();
                statement.Span = ReadSpan();
                break;
            case StatementKind.Split:
                statement.Local = _input.ReadInt();
                statement.Value.Code = _input.ReadInt();
                statement.Place = ReadPlace();
                statement.Value.FirstOperand = Program.Operands.Count;
                statement.Value.OperandCount = ReadOperands(1);
                statement.Span = ReadSpan();
                break;
        }

        Program.Statements.Add(statement);
    }

    private Rvalue ReadRvalue()
    {
        var value = new Rvalue { Kind = (RvalueKind)_input.ReadBelow(Kinds.Rvalues), FirstOperand = Program.Operands.Count, FirstPiece = Program.Pieces.Count };
        value.Type = -1;
        switch (value.Kind)
        {
            case RvalueKind.Use:
                value.OperandCount = ReadOperands(1);
                break;
            case RvalueKind.Share:
            case RvalueKind.LengthOf:
            case RvalueKind.Hold:
            case RvalueKind.Take:
            case RvalueKind.IsNull:
                value.Place = ReadPlace();
                break;
            case RvalueKind.Join:
                value.PieceCount = Count();
                for (int i = 0; i < value.PieceCount && !_input.HasFailed; i++)
                {
                    ReadPiece();
                }

                break;
            case RvalueKind.Repeat:
                value.OperandCount = ReadOperands(2);
                break;
            case RvalueKind.Binary:
                value.Code = _input.ReadBelow(Kinds.BinaryOperators);
                value.OperandCount = ReadOperands(2);
                break;
            case RvalueKind.Unary:
                value.Code = _input.ReadBelow(Kinds.UnaryOperators);
                value.OperandCount = ReadOperands(1);
                break;
            case RvalueKind.Convert:
                value.OperandCount = ReadOperands(1);
                value.Type = ReadType();
                value.Flag = _input.ReadBool();
                break;
            case RvalueKind.Construct:
                value.Code = _input.ReadInt();
                value.OperandCount = ReadOperands(Count());
                break;
            case RvalueKind.AllocateArray:
                value.Type = ReadType();
                value.OperandCount = ReadOperands(1);
                break;
            case RvalueKind.NewArray:
                value.Type = ReadType();
                value.OperandCount = ReadOperands(Count());
                break;
            case RvalueKind.Borrow:
                value.Place = ReadPlace();
                value.Flag = _input.ReadBool();
                value.IsWidened = _input.ReadBool();
                value.IsLent = _input.ReadBool();
                value.Code = _input.ReadBool() ? _input.ReadInt() : -1;
                break;
            case RvalueKind.LendNull:
                value.Type = ReadType();
                value.Flag = _input.ReadBool();
                break;
            case RvalueKind.Wrap:
                value.Place = new Place { Root = _input.ReadInt() };
                break;
            case RvalueKind.Unwrap:
                value.Place = new Place { Root = _input.ReadInt() };
                value.Flag = _input.ReadBool();
                break;
            case RvalueKind.IsClass:
                value.Place = ReadPlace();
                value.Code = _input.ReadInt();
                break;
            case RvalueKind.Upcast:
            case RvalueKind.Downcast:
                value.Place = new Place { Root = _input.ReadInt() };
                value.Code = _input.ReadInt();
                break;
            case RvalueKind.ReadInput:
                value.Flag = _input.ReadBool();
                break;
            case RvalueKind.RandomSeed:
                break;
            case RvalueKind.OpenFile:
                value.Place = ReadPlace();
                value.Flag = _input.ReadBool();
                break;
            case RvalueKind.SystemCall:
                value.Code = _input.ReadBelow(Kinds.SystemFunctions);
                value.OperandCount = ReadOperands(Count());
                break;
            case RvalueKind.Transfer:
                value.OperandCount = ReadOperands(1);
                value.Place = ReadPlace();
                value.OperandCount += ReadOperands(2);
                value.Flag = _input.ReadBool();
                break;
            case RvalueKind.BorrowRange:
                value.Place = ReadPlace();
                for (int bound = 1; bound <= 2; bound++)
                {
                    if (_input.ReadBool())
                    {
                        value.Code += bound;
                        value.OperandCount += ReadOperands(1);
                    }
                }

                value.Flag = _input.ReadBool();
                break;
            case RvalueKind.ConstSlice:
                value.Type = ReadType();
                value.OperandCount = ReadOperands(Count());
                value.Flag = _input.ReadBool();
                break;
        }

        return value;
    }

    private void ReadPiece()
    {
        var piece = new Piece { Kind = (PieceKind)_input.ReadBelow(Kinds.Pieces), FirstOperand = Program.Operands.Count };
        if (piece.Kind != PieceKind.Value)
        {
            piece.Characters = ReadPlace();
        }

        piece.OperandCount = ReadOperands(piece.Kind switch
        {
            PieceKind.Value => 1,
            PieceKind.Slice => 2,
            _ => 0,
        });
        Program.Pieces.Add(piece);
    }

    // Returns the count.
    private int ReadOperands(int count)
    {
        for (int i = 0; i < count && !_input.HasFailed; i++)
        {
            var operand = new Operand { Kind = (OperandKind)_input.ReadBelow(Kinds.Operands), Type = -1 };
            switch (operand.Kind)
            {
                case OperandKind.Copy:
                    operand.Place = ReadPlace();
                    break;
                case OperandKind.Move:
                    operand.Place = new Place { Root = _input.ReadInt() };
                    break;
                case OperandKind.Integer:
                case OperandKind.Floating:
                    operand.Type = ReadType();
                    operand.Value = _input.Read();
                    break;
                case OperandKind.Bool:
                    operand.Value = _input.ReadBelow(2);
                    break;
                case OperandKind.String:
                    operand.Value = ReadString();
                    break;
                case OperandKind.LineEnd:
                    break;
                case OperandKind.Zero:
                case OperandKind.Null:
                    operand.Type = ReadType();
                    break;
            }

            Program.Operands.Add(operand);
        }

        return count;
    }

    private Place ReadPlace()
    {
        var place = new Place { Root = _input.ReadInt(), First = Program.Projections.Count, Count = Count() };
        for (int i = 0; i < place.Count && !_input.HasFailed; i++)
        {
            var projection = new Projection { Kind = (ProjectionKind)_input.ReadBelow(Kinds.Projections) };
            if (projection.Kind is ProjectionKind.Field or ProjectionKind.Index or ProjectionKind.As)
            {
                projection.Id = _input.ReadInt();
            }
            else if (projection.Kind == ProjectionKind.NonNull)
            {
                projection.IsAsserted = _input.ReadBool();
                projection.IsReferenced = _input.ReadBool();
                projection.IsTrusted = _input.ReadBool();
            }

            Program.Projections.Add(projection);
        }

        return place;
    }
}

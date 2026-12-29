using System;
using System.Collections.Generic;
using System.Text;

namespace SafeSharp.MiddleEnd;

// Writes the format that MirReader reads. Strings and types get their numbers again, in the order in which they occur.
internal sealed class MirWriter
{
    private const int FullText = 60_000;

    private readonly StringBuilder _text = new();
    private readonly Dictionary<int, int> _strings = new();
    private readonly Dictionary<int, int> _types = new();

    public void Write(in Mir mir)
    {
        _text.Append(MirReader.Version).Append('\n');
        Number(mir.Classes.Count);
        foreach (var type in mir.Classes)
        {
            Class(in mir, type);
        }

        Number(mir.Methods.Count);
        foreach (var method in mir.Methods)
        {
            Method(in mir, method);
        }

        Number(mir.EntryPoint);
        Number(mir.Files.Count);
        foreach (var file in mir.Files)
        {
            String(in mir, file.Path);
            String(in mir, file.Name);
        }

        Flush();
    }

    private void Flush()
    {
        Console.Write(_text.ToString());
        _text.Clear();
    }

    private void Number(long value)
    {
        _text.Append(value).Append('\n');
        if (_text.Length > FullText)
        {
            Flush();
        }
    }

    private void Flag(bool value) => Number(value ? 1 : 0);

    private void String(in Mir mir, int id)
    {
        if (_strings.TryGetValue(id, out int known))
        {
            Number(known);
            return;
        }

        string value = mir.Strings[id];
        Number(0);
        Number(value.Length);
        foreach (char unit in value)
        {
            Number(unit);
        }

        _strings.Add(id, _strings.Count + 1);
    }

    private void OptionalString(in Mir mir, int id)
    {
        Flag(id >= 0);
        if (id >= 0)
        {
            String(in mir, id);
        }
    }

    private void Type(in Mir mir, int id)
    {
        if (_types.TryGetValue(id, out int known))
        {
            Number(known);
            return;
        }

        var type = mir.Types[id];
        Number(0);
        Number((int)type.Kind);
        Number(type.Class);
        Flag(type.IsLent);
        Flag(type.Element >= 0);
        if (type.Element >= 0)
        {
            Type(in mir, type.Element);
        }

        _types.Add(id, _types.Count + 1);
    }

    private void Span(in Mir mir, int id)
    {
        Flag(id >= 0);
        if (id >= 0)
        {
            var span = mir.Spans[id];
            String(in mir, span.File);
            Number(span.StartLine);
            Number(span.StartColumn);
            Number(span.EndLine);
            Number(span.EndColumn);
        }
    }

    private void Class(in Mir mir, ClassInfo type)
    {
        Number(type.Id);
        String(in mir, type.Name);
        Flag(type.IsStruct);
        OptionalString(in mir, type.TypeParameter);
        Flag(type.IsResource);
        Flag(type.IsLock);
        Flag(type.CanBeShared);
        Flag(type.IsDisposable);
        Flag(type.IsShared);
        Flag(type.IsThread);
        Flag(type.IsInterface);
        if (type.IsInterface)
        {
            Number(type.ImplementerCount);
            for (int i = 0; i < type.ImplementerCount; i++)
            {
                Number(mir.Implementers[type.FirstImplementer + i]);
            }
        }

        Number(type.FieldCount);
        for (int i = 0; i < type.FieldCount; i++)
        {
            var field = mir.Fields[type.FirstField + i];
            String(in mir, field.Name);
            Type(in mir, field.Type);
        }
    }

    private void Method(in Mir mir, MethodInfo method)
    {
        Number(method.Id);
        String(in mir, method.Name);
        Type(in mir, method.ReturnType);
        Number(method.ParameterCount);
        Flag(method.IsOfLibrary);
        Number(method.LocalCount);
        for (int i = 0; i < method.LocalCount; i++)
        {
            var local = mir.Locals[method.FirstLocal + i];
            Number(local.Id);
            Type(in mir, local.Type);
            Number((int)local.Kind);
            OptionalString(in mir, local.Name);
            Flag(local.IsScoped);
        }

        Number((int)method.Trusted);
        if (method.Trusted != TrustedKind.None)
        {
            Number(method.Target);
        }

        if (method.Trusted == TrustedKind.LockedWithTest)
        {
            Number(method.Test);
        }

        Number(method.BlockCount);
        for (int i = 0; i < method.BlockCount; i++)
        {
            var block = mir.Blocks[method.FirstBlock + i];
            Number(block.StatementCount);
            for (int n = 0; n < block.StatementCount; n++)
            {
                Statement(in mir, mir.Statements[block.FirstStatement + n]);
            }

            Terminator(in mir, block);
        }
    }

    private void Terminator(in Mir mir, Block block)
    {
        Number((int)block.Kind);
        switch (block.Kind)
        {
            case TerminatorKind.Goto:
                Number(block.Next);
                break;
            case TerminatorKind.CondBranch:
                Operands(in mir, block.FirstOperand, 1);
                Number(block.Next);
                Number(block.Otherwise);
                break;
            case TerminatorKind.Call:
                Number(block.Callee);
                Number(block.OperandCount);
                Operands(in mir, block.FirstOperand, block.OperandCount);
                Flag(block.HasDestination);
                if (block.HasDestination)
                {
                    Place(in mir, block.Destination);
                }

                Number(block.Next);
                Span(in mir, block.Span);
                break;
            case TerminatorKind.Return:
                break;
            case TerminatorKind.Fail:
                Number((int)block.Failure);
                Span(in mir, block.Span);
                break;
        }
    }

    private void Statement(in Mir mir, Statement statement)
    {
        Number((int)statement.Kind);
        switch (statement.Kind)
        {
            case StatementKind.Assign:
                Place(in mir, statement.Place);
                Rvalue(in mir, statement.Value);
                Span(in mir, statement.Span);
                break;
            case StatementKind.Replace:
                Place(in mir, statement.Place);
                Operands(in mir, statement.Value.FirstOperand, 1);
                Span(in mir, statement.Span);
                break;
            case StatementKind.Check:
                Place(in mir, statement.Place);
                Span(in mir, statement.Span);
                break;
            case StatementKind.Rebind:
                Number(statement.Local);
                Place(in mir, statement.Place);
                Span(in mir, statement.Span);
                break;
            case StatementKind.Write:
                Number(statement.Value.OperandCount);
                Operands(in mir, statement.Value.FirstOperand, statement.Value.OperandCount);
                Flag(statement.Value.Flag);
                break;
            case StatementKind.WriteLineEnd:
                Flag(statement.Value.Flag);
                break;
            case StatementKind.StorageDead:
            case StatementKind.Drop:
                Number(statement.Local);
                break;
            case StatementKind.Close:
                Number(statement.Local);
                Span(in mir, statement.Span);
                break;
            case StatementKind.Split:
                Number(statement.Local);
                Number(statement.Value.Code);
                Place(in mir, statement.Place);
                Operands(in mir, statement.Value.FirstOperand, 1);
                Span(in mir, statement.Span);
                break;
        }
    }

    private void Rvalue(in Mir mir, Rvalue value)
    {
        Number((int)value.Kind);
        switch (value.Kind)
        {
            case RvalueKind.Use:
            case RvalueKind.Repeat:
                Operands(in mir, value.FirstOperand, value.OperandCount);
                break;
            case RvalueKind.Share:
            case RvalueKind.LengthOf:
            case RvalueKind.Hold:
            case RvalueKind.Take:
            case RvalueKind.IsNull:
                Place(in mir, value.Place);
                break;
            case RvalueKind.Join:
                Number(value.PieceCount);
                for (int i = 0; i < value.PieceCount; i++)
                {
                    Piece(in mir, mir.Pieces[value.FirstPiece + i]);
                }

                break;
            case RvalueKind.Binary:
            case RvalueKind.Unary:
                Number(value.Code);
                Operands(in mir, value.FirstOperand, value.OperandCount);
                break;
            case RvalueKind.Convert:
                Operands(in mir, value.FirstOperand, 1);
                Type(in mir, value.Type);
                Flag(value.Flag);
                break;
            case RvalueKind.Construct:
            case RvalueKind.SystemCall:
                Number(value.Code);
                Number(value.OperandCount);
                Operands(in mir, value.FirstOperand, value.OperandCount);
                break;
            case RvalueKind.AllocateArray:
                Type(in mir, value.Type);
                Operands(in mir, value.FirstOperand, 1);
                break;
            case RvalueKind.NewArray:
                Type(in mir, value.Type);
                Number(value.OperandCount);
                Operands(in mir, value.FirstOperand, value.OperandCount);
                break;
            case RvalueKind.Borrow:
                Place(in mir, value.Place);
                Flag(value.Flag);
                Flag(value.IsWidened);
                Flag(value.IsLent);
                Flag(value.Code >= 0);
                if (value.Code >= 0)
                {
                    Number(value.Code);
                }

                break;
            case RvalueKind.LendNull:
                Type(in mir, value.Type);
                Flag(value.Flag);
                break;
            case RvalueKind.Wrap:
                Number(value.Place.Root);
                break;
            case RvalueKind.Unwrap:
                Number(value.Place.Root);
                Flag(value.Flag);
                break;
            case RvalueKind.IsClass:
                Place(in mir, value.Place);
                Number(value.Code);
                break;
            case RvalueKind.Upcast:
            case RvalueKind.Downcast:
                Number(value.Place.Root);
                Number(value.Code);
                break;
            case RvalueKind.ReadInput:
                Flag(value.Flag);
                break;
            case RvalueKind.RandomSeed:
                break;
            case RvalueKind.OpenFile:
                Place(in mir, value.Place);
                Flag(value.Flag);
                break;
            case RvalueKind.Transfer:
                Operands(in mir, value.FirstOperand, 1);
                Place(in mir, value.Place);
                Operands(in mir, value.FirstOperand + 1, 2);
                Flag(value.Flag);
                break;
            case RvalueKind.BorrowRange:
                Place(in mir, value.Place);
                bool hasStart = value.Code % 2 == 1;
                Flag(hasStart);
                Operands(in mir, value.FirstOperand, hasStart ? 1 : 0);
                Flag(value.Code >= 2);
                Operands(in mir, value.FirstOperand + (hasStart ? 1 : 0), value.Code >= 2 ? 1 : 0);
                Flag(value.Flag);
                break;
            case RvalueKind.ConstSlice:
                Type(in mir, value.Type);
                Number(value.OperandCount);
                Operands(in mir, value.FirstOperand, value.OperandCount);
                Flag(value.Flag);
                break;
        }
    }

    private void Piece(in Mir mir, Piece piece)
    {
        Number((int)piece.Kind);
        if (piece.Kind != PieceKind.Value)
        {
            Place(in mir, piece.Characters);
        }

        Operands(in mir, piece.FirstOperand, piece.OperandCount);
    }

    private void Operands(in Mir mir, int first, int count)
    {
        for (int i = 0; i < count; i++)
        {
            var operand = mir.Operands[first + i];
            Number((int)operand.Kind);
            switch (operand.Kind)
            {
                case OperandKind.Copy:
                    Place(in mir, operand.Place);
                    break;
                case OperandKind.Move:
                    Number(operand.Place.Root);
                    break;
                case OperandKind.Integer:
                case OperandKind.Floating:
                    Type(in mir, operand.Type);
                    Number(operand.Value);
                    break;
                case OperandKind.Bool:
                    Number(operand.Value);
                    break;
                case OperandKind.String:
                    String(in mir, (int)operand.Value);
                    break;
                case OperandKind.LineEnd:
                    break;
                case OperandKind.Zero:
                case OperandKind.Null:
                    Type(in mir, operand.Type);
                    break;
            }
        }
    }

    private void Place(in Mir mir, Place place)
    {
        Number(place.Root);
        Number(place.Count);
        for (int i = 0; i < place.Count; i++)
        {
            var projection = mir.Projections[place.First + i];
            Number((int)projection.Kind);
            if (projection.Kind is ProjectionKind.Field or ProjectionKind.Index or ProjectionKind.As)
            {
                Number(projection.Id);
            }
            else if (projection.Kind == ProjectionKind.NonNull)
            {
                Flag(projection.IsAsserted);
                Flag(projection.IsReferenced);
                Flag(projection.IsTrusted);
            }
        }
    }
}

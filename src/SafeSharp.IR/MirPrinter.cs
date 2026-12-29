using System.Collections.Immutable;
using System.Globalization;
using System.Text;
using System.Text.Json;

namespace SafeSharp.IR;

/// <summary>Deterministic textual dump. The format is for humans and tests; it is not a stable interchange format.</summary>
public static class MirPrinter
{
    public static string Print(MirProgram program)
    {
        var text = new StringBuilder();
        foreach (var type in program.Classes)
        {
            text.Append($"{(type.IsStruct ? "struct" : type.IsLock ? "lock" : type.IsInterface ? "interface" : "class")} {type.Name}\n");
            foreach (var implementer in type.Implementers ?? [])
            {
                text.Append($"  {program.Classes[implementer.Index].Name}\n");
            }

            for (int i = 0; i < type.Fields.Length; i++)
            {
                text.Append($"  {i}: {TypeName(program.Classes, type.Fields[i].Type)} {type.Fields[i].Name}\n");
            }
        }

        foreach (var method in program.Methods)
        {
            if (text.Length > 0)
            {
                text.Append('\n');
            }

            PrintMethod(text, program, method);
        }

        return text.ToString();
    }

    public static string TypeName(ImmutableArray<MirClass> classes, MirType type) => type.Kind switch
    {
        MirTypeKind.Void => "void",
        MirTypeKind.Bool => "bool",
        MirTypeKind.Char => "char",
        MirTypeKind.SByte or MirTypeKind.Int16 or MirTypeKind.Int32 or MirTypeKind.Int64 => $"i{type.Bits}",
        MirTypeKind.Byte or MirTypeKind.UInt16 or MirTypeKind.UInt32 or MirTypeKind.UInt64 => $"u{type.Bits}",
        MirTypeKind.Single => "f32",
        MirTypeKind.Double => "f64",
        MirTypeKind.String => "str",
        MirTypeKind.Struct => $"Val<{classes[type.Class.Index].Name}>", // Distinct from scalars: a type can be named i32.
        MirTypeKind.Owner => $"Own<{classes[type.Class.Index].Name}>",
        MirTypeKind.Shared => classes[type.Class.Index].Name,
        MirTypeKind.Array => $"Own<{TypeName(classes, type.Element!)}[]>",
        MirTypeKind.Nullable => $"{TypeName(classes, type.Element!)}?",
        MirTypeKind.SharedReference => $"{(type.IsLent ? "lent " : "")}in {TypeName(classes, type.Referent)}",
        MirTypeKind.ExclusiveReference => $"{(type.IsLent ? "lent " : "")}ref {TypeName(classes, type.Referent)}",
        MirTypeKind.Hold => "hold",
        MirTypeKind.Slice => $"[{TypeName(classes, type.Element!)}]",
        _ => throw new InvalidOperationException($"Unknown type {type}."),
    };

    private static void PrintMethod(StringBuilder text, MirProgram program, MirMethod method)
    {
        string entry = method.Id == program.EntryPoint ? " entry" : "";
        text.Append($"fn {method.Name} -> {TypeName(program.Classes, method.ReturnType)}{entry}\n  locals:\n");
        foreach (var local in method.Locals)
        {
            string kind = local.Kind switch
            {
                MirLocalKind.Return => "return",
                MirLocalKind.Parameter => $"param {(local.IsScoped ? "scoped " : "")}{local.Name}",
                MirLocalKind.User => $"local {local.Name}",
                MirLocalKind.Temporary => "temp",
                _ => throw new InvalidOperationException($"Unknown local kind {local.Kind}."),
            };
            text.Append($"    {local.Id}: {TypeName(program.Classes, local.Type)} ({kind})\n");
        }

        if (method.Trusted is { } trusted)
        {
            string how = trusted is MirParallelCall ? "parallel" : trusted is MirStartedCall ? "started" : trusted is MirLockedCall { Test: { } test } ? $"locked, waits for {program.Methods[test.Index].Name}" : "locked";
            text.Append($"  {how}: {program.Methods[trusted.Target.Index].Name}\n");
            return;
        }

        for (int i = 0; i < method.Blocks.Length; i++)
        {
            text.Append($"  {new BlockId(i)}:\n");
            foreach (var statement in method.Blocks[i].Statements)
            {
                text.Append($"    {Format(program, statement)}\n");
            }

            text.Append($"    {Format(program, method.Blocks[i].Terminator)}\n");
        }
    }

    private static string Format(MirProgram program, MirStatement statement) => statement switch
    {
        MirStatement.Assign a => $"{a.Destination} = {Format(program, a.Value)}",
        MirStatement.Replace r => $"replace {r.Destination} = {Format(program, r.Value)}",
        MirStatement.Check c => $"check {c.Place}",
        MirStatement.Rebind r => $"rebind {r.Reference} = {r.Place}",
        MirStatement.Split s => $"{s.First}, {s.Second} = split {s.Source} at {Format(program, s.Position)}",
        MirStatement.Write w => $"write{(w.IsError ? "_error" : "")} {string.Join(", ", w.Values.Select(v => Format(program, v)))}",
        MirStatement.WriteLineEnd e => e.IsError ? "write_error_line_end" : "write_line_end",
        MirStatement.StorageDead s => $"storage_dead {s.Local}",
        MirStatement.Drop d => $"drop {d.Owner}",
        MirStatement.Close c => $"close {c.Owner}",
        _ => throw new InvalidOperationException($"Unknown statement {statement.GetType().Name}."),
    };

    private static string Format(MirProgram program, MirRvalue value) => value switch
    {
        MirRvalue.Construct c => $"new {program.Classes[c.Class.Index].Name}({string.Join(", ", c.Fields.Select(f => Format(program, f)))})",
        MirRvalue.AllocateArray a => $"new {TypeName(program.Classes, a.Element)}[{Format(program, a.Length)}]",
        MirRvalue.NewArray a => $"new {TypeName(program.Classes, a.Element)}[]({string.Join(", ", a.Elements.Select(e => Format(program, e)))})",
        MirRvalue.LengthOf l => $"length {l.Place}",
        MirRvalue.Convert c => $"convert{(c.IsChecked ? " checked" : "")} {Format(program, c.Operand)} to {TypeName(program.Classes, c.Type)}",
        MirRvalue.RandomSeed => "random seed",
        MirRvalue.SystemCall c => $"system {c.Function}({string.Join(", ", c.Arguments.Select(a => Format(program, a)))})",
        MirRvalue.OpenFile o => $"open {(o.IsNew ? "new " : "")}file {o.Path}",
        MirRvalue.Transfer t => $"{(t.IsWrite ? "write" : "read")} {t.Buffer} at {Format(program, t.Start)} length {Format(program, t.Count)} with {Format(program, t.Handle)}",
        MirRvalue.ReadInput read => read.IsPeek ? "peek input" : "read input",
        MirRvalue.Borrow b => $"{(b.IsLent ? "lend" : "borrow")} {(b.IsExclusive ? "exclusive" : "shared")} {b.Place}{(b.Interface is { } id ? $" as {program.Classes[id.Index].Name}" : "")}{(b.IsWidened ? " as nullable" : "")}",
        MirRvalue.BorrowRange b => $"borrow {(b.IsExclusive ? "exclusive" : "shared")} {b.Source}[{(b.Start is { } start ? Format(program, start) : "")}..{(b.Length is { } length ? $" length {Format(program, length)}" : "")}]",
        MirRvalue.ConstSlice c => $"constant {(c.IsExclusive ? "exclusive " : "")}{TypeName(program.Classes, c.Element)}[{string.Join(", ", c.Elements.Select(e => Format(program, e)))}]",
        MirRvalue.LendNull n => $"lend {(n.IsExclusive ? "exclusive" : "shared")} null",
        MirRvalue.Hold h => $"hold {h.Place}",
        MirRvalue.Take t => $"take {t.Place}",
        MirRvalue.IsNull n => $"is_null {n.Place}",
        MirRvalue.Wrap w => $"wrap {w.Source}",
        MirRvalue.IsClass c => $"is {program.Classes[c.Class.Index].Name} {c.Place}",
        MirRvalue.Upcast u => $"upcast {u.Source} to {program.Classes[u.Interface.Index].Name}",
        MirRvalue.Downcast d => $"downcast {d.Source} to {program.Classes[d.Class.Index].Name}",
        MirRvalue.Unwrap u => $"unwrap{(u.IsTrusted ? " trusted" : "")} {u.Source}",
        MirRvalue.Use u => Format(program, u.Operand),
        MirRvalue.Share s => $"share {s.Place}",
        MirRvalue.Join j => $"join({string.Join(", ", j.Pieces.Select(p => Format(program, p)))})",
        MirRvalue.Repeat r => $"repeat({Format(program, r.Character)}, {Format(program, r.Count)})",
        MirRvalue.Binary b => $"{b.Operator}({Format(program, b.Left)}, {Format(program, b.Right)})",
        MirRvalue.Unary u => $"{u.Operator}({Format(program, u.Operand)})",
        _ => throw new InvalidOperationException($"Unknown rvalue {value.GetType().Name}."),
    };

    private static string Integer(MirOperand.ConstInteger constant) => constant.Type == MirType.UInt64
        ? ((ulong)constant.Value).ToString(CultureInfo.InvariantCulture)
        : constant.Value.ToString(CultureInfo.InvariantCulture);

    private static string Format(MirProgram program, MirPiece piece) => piece switch
    {
        MirPiece.Value v => Format(program, v.Operand),
        MirPiece.Elements e => $"elements {e.Array}",
        MirPiece.Slice s => $"slice {s.Source} at {Format(program, s.Start)} length {Format(program, s.Length)}",
        _ => throw new InvalidOperationException($"Unknown piece {piece.GetType().Name}."),
    };

    private static string Format(MirProgram program, MirOperand operand) => operand switch
    {
        MirOperand.Copy c => $"copy {c.Place}",
        MirOperand.Move m => $"move {m.Source}",
        MirOperand.ConstInteger c => $"const {Integer(c)}{(c.Type == MirType.Int32 ? "" : $" {TypeName(program.Classes, c.Type)}")}",
        MirOperand.ConstFloating c => $"const {c.Value.ToString("R", CultureInfo.InvariantCulture)} {TypeName(program.Classes, c.Type)}",
        MirOperand.ConstString c => $"const \"{string.Concat(c.Value.Select(Escape))}\"",
        MirOperand.LineEnd => "line_end",
        MirOperand.ConstZero c => $"zero {TypeName(program.Classes, c.Type)}",
        MirOperand.ConstNull c => $"null {TypeName(program.Classes, c.Type)}",
        MirOperand.ConstBool c => c.Value ? "const true" : "const false",
        _ => throw new InvalidOperationException($"Unknown operand {operand.GetType().Name}."),
    };

    /// <summary>As in JSON, whose encoder refuses half of a surrogate pair.</summary>
    private static string Escape(char character) =>
        char.IsSurrogate(character) ? $"\\u{(int)character:X4}" : JsonEncodedText.Encode(character.ToString()).ToString();

    private static string Format(MirProgram program, MirTerminator terminator) => terminator switch
    {
        MirTerminator.Goto g => $"goto {g.Target}",
        MirTerminator.CondBranch b => $"branch {Format(program, b.Condition)} ? {b.IfTrue} : {b.IfFalse}",
        MirTerminator.Call c =>
            (c.Destination is { } destination ? $"{destination} = " : "")
            + $"call {program.Methods[c.Callee.Index].Name} [{string.Join(", ", c.Arguments.Select(a => Format(program, a)))}] then {c.Next}",
        MirTerminator.Return => "return",
        MirTerminator.Fail f => $"fail {f.Reason}",
        _ => throw new InvalidOperationException($"Unknown terminator {terminator.GetType().Name}."),
    };
}

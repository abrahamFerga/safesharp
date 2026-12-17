using System.Collections.Immutable;
using System.Globalization;
using System.Text;

namespace SafeSharp.IR;

/// <summary>Deterministic textual dump. The format is for humans and tests; it is not a stable interchange format.</summary>
public static class MirPrinter
{
    public static string Print(MirProgram program)
    {
        var text = new StringBuilder();
        foreach (var type in program.Classes)
        {
            text.Append($"class {type.Name}\n");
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
        MirTypeKind.Int32 => "i32",
        MirTypeKind.Bool => "bool",
        MirTypeKind.Owner => $"Own<{classes[type.Class.Index].Name}>", // Distinct from scalars: a class can be named i32.
        MirTypeKind.Array => "Own<i32[]>",
        MirTypeKind.SharedReference => $"in {TypeName(classes, type.Referent)}",
        MirTypeKind.ExclusiveReference => $"ref {TypeName(classes, type.Referent)}",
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
                MirLocalKind.Parameter => $"param {local.Name}",
                MirLocalKind.User => $"local {local.Name}",
                MirLocalKind.Temporary => "temp",
                _ => throw new InvalidOperationException($"Unknown local kind {local.Kind}."),
            };
            text.Append($"    {local.Id}: {TypeName(program.Classes, local.Type)} ({kind})\n");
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
        MirStatement.StorageDead s => $"storage_dead {s.Local}",
        MirStatement.Drop d => $"drop {d.Owner}",
        _ => throw new InvalidOperationException($"Unknown statement {statement.GetType().Name}."),
    };

    private static string Format(MirProgram program, MirRvalue value) => value switch
    {
        MirRvalue.Allocate a => $"allocate {program.Classes[a.Class.Index].Name}",
        MirRvalue.AllocateArray a => $"allocate i32[{Format(a.Length)}]",
        MirRvalue.ArrayLength l => $"length {l.Array}",
        MirRvalue.Borrow b => $"borrow {(b.IsExclusive ? "exclusive" : "shared")} {b.Place}",
        MirRvalue.Use u => Format(u.Operand),
        MirRvalue.Binary b => $"{b.Operator}({Format(b.Left)}, {Format(b.Right)})",
        MirRvalue.Unary u => $"{u.Operator}({Format(u.Operand)})",
        _ => throw new InvalidOperationException($"Unknown rvalue {value.GetType().Name}."),
    };

    private static string Format(MirOperand operand) => operand switch
    {
        MirOperand.Copy c => $"copy {c.Place}",
        MirOperand.Move m => $"move {m.Source}",
        MirOperand.ConstInt32 c => $"const {c.Value.ToString(CultureInfo.InvariantCulture)}",
        MirOperand.ConstBool c => c.Value ? "const true" : "const false",
        _ => throw new InvalidOperationException($"Unknown operand {operand.GetType().Name}."),
    };

    private static string Format(MirProgram program, MirTerminator terminator) => terminator switch
    {
        MirTerminator.Goto g => $"goto {g.Target}",
        MirTerminator.CondBranch b => $"branch {Format(b.Condition)} ? {b.IfTrue} : {b.IfFalse}",
        MirTerminator.Call c =>
            (c.Destination is { } destination ? $"{destination} = " : "")
            + $"call {program.Methods[c.Callee.Index].Name} [{string.Join(", ", c.Arguments.Select(Format))}] then {c.Next}",
        MirTerminator.Return => "return",
        _ => throw new InvalidOperationException($"Unknown terminator {terminator.GetType().Name}."),
    };
}

using System.Globalization;
using System.Text;
using SafeSharp.IR;

namespace SafeSharp.Backend.LLVM;

/// <summary>
/// Emits textual LLVM IR. Integer arithmetic is emitted without nsw/nuw because C# wraps by default, and no pointer or
/// function attributes are emitted: none has been justified yet. In particular, mustprogress must never be added,
/// because C# permits side-effect-free infinite loops.
/// </summary>
public static class LlvmEmitter
{
    public const string TargetTriple = "x86_64-pc-windows-msvc";

    /// <summary>Layout of <see cref="TargetTriple"/> in LLVM 19.1; a test compares it with the installed tools.</summary>
    public const string DataLayout = "e-m:w-p270:32:32-p271:32:32-p272:64:64-i64:64-i128:128-f80:128-n8:16:32:64-S128";

    /// <summary>
    /// Heap objects come from the C runtime. calloc provides the zero initialization of C#. Out of memory ends the
    /// program; the loop after abort keeps the block terminated without assuming that abort does not return.
    /// </summary>
    private const string HeapFunctions = """

        declare ptr @calloc(i64, i64)
        declare void @free(ptr)
        declare void @abort()

        define internal ptr @safesharp_allocate(i64 %size) {
        entry:
          %object = call ptr @calloc(i64 1, i64 %size)
          %failed = icmp eq ptr %object, null
          br i1 %failed, label %out_of_memory, label %done
        out_of_memory:
          call void @abort()
          br label %out_of_memory
        done:
          ret ptr %object
        }

        """;

    public static string Emit(VerifiedMirProgram verified, string sourceFileName)
    {
        var program = verified.Program;
        var text = new StringBuilder();
        text.Append($"source_filename = {Quote(sourceFileName)}\n");
        text.Append($"target datalayout = \"{DataLayout}\"\n");
        text.Append($"target triple = \"{TargetTriple}\"\n");
        if (program.Classes.Length > 0)
        {
            text.Append('\n');
            foreach (var type in program.Classes)
            {
                // Objects without fields still need an allocation of their own.
                var fields = type.Fields.IsEmpty ? ["i8"] : type.Fields.Select(f => StorageTypeName(f.Type));
                text.Append($"{ClassName(type)} = type {{ {string.Join(", ", fields)} }}\n");
            }

            text.Append(HeapFunctions.ReplaceLineEndings("\n"));
        }

        foreach (var method in program.Methods)
        {
            new MethodEmitter(text, program, method).Emit();
        }

        text.Append("\ndefine i32 @main() {\nentry:\n");
        text.Append($"  %status = call i32 {Symbol(program.Methods[program.EntryPoint.Index])}()\n");
        text.Append("  ret i32 %status\n}\n");
        return text.ToString();
    }

    private static string TypeName(MirType type) => type.Kind switch
    {
        MirTypeKind.Void => "void",
        MirTypeKind.Int32 => "i32",
        MirTypeKind.Bool => "i1",
        MirTypeKind.Owner or MirTypeKind.SharedReference or MirTypeKind.ExclusiveReference => "ptr",
        _ => throw new InvalidOperationException($"Unknown type {type}."),
    };

    /// <summary>
    /// Type of a variable or field in memory. A bool occupies a whole byte that is 0 or 1, so that a reference can refer
    /// to either of them.
    /// </summary>
    private static string StorageTypeName(MirType type) => type == MirType.Bool ? "i8" : TypeName(type);

    private static string ClassName(MirClass type) => "%" + Quote(type.Name);

    /// <summary>Method names contain '.' and '(', so they cannot collide with C runtime symbols.</summary>
    private static string Symbol(MirMethod method) => "@" + Quote(method.Name);

    private static string Quote(string value)
    {
        var quoted = new StringBuilder("\"");
        foreach (byte b in Encoding.UTF8.GetBytes(value))
        {
            if (b is >= 0x20 and < 0x7F and not (byte)'"' and not (byte)'\\')
            {
                quoted.Append((char)b);
            }
            else
            {
                quoted.Append('\\').Append(b.ToString("X2", CultureInfo.InvariantCulture));
            }
        }

        return quoted.Append('"').ToString();
    }

    private sealed class MethodEmitter(StringBuilder text, MirProgram program, MirMethod method)
    {
        private int _nextRegister;

        public void Emit()
        {
            var parameters = method.Locals.Skip(1).Take(method.ParameterCount).ToArray();
            string signature = string.Join(", ", parameters.Select(p => $"{TypeName(p.Type)} %arg{p.Id.Index}"));
            text.Append($"\ndefine internal {TypeName(method.ReturnType)} {Symbol(method)}({signature}) {{\nentry:\n");
            foreach (var local in method.Locals.Where(l => l.Type != MirType.Void))
            {
                text.Append($"  {Slot(local.Id)} = alloca {StorageTypeName(local.Type)}\n");
            }

            foreach (var parameter in parameters)
            {
                Store(parameter.Type, Slot(parameter.Id), $"%arg{parameter.Id.Index}");
            }

            text.Append("  br label %bb0\n");
            for (int i = 0; i < method.Blocks.Length; i++)
            {
                text.Append($"bb{i}:\n");
                foreach (var statement in method.Blocks[i].Statements)
                {
                    EmitStatement(statement);
                }

                EmitTerminator(method.Blocks[i].Terminator);
            }

            text.Append("}\n");
        }

        private static string Slot(LocalId local) => $"%local{local.Index}";

        private string NewRegister() => $"%r{_nextRegister++}";

        private MirClass ClassOf(LocalId owner) => program.Classes[method.Locals[owner.Index].Type.Class.Index];

        private MirType TypeOf(Place place)
        {
            var type = method.Locals[place.Root.Index].Type;
            return place.IsReferent ? type.Referent
                : place.Field is { } field ? ClassOf(place.Root).Fields[field.Index].Type
                : type;
        }

        private MirType TypeOf(MirOperand operand) => operand switch
        {
            MirOperand.Copy copy => TypeOf(copy.Place),
            MirOperand.Move move => TypeOf(new Place(move.Source)),
            MirOperand.ConstInt32 => MirType.Int32,
            MirOperand.ConstBool => MirType.Bool,
            _ => throw new InvalidOperationException($"Unknown operand {operand.GetType().Name}."),
        };

        /// <summary>Returns a register or constant, without its type.</summary>
        private string Load(MirOperand operand)
        {
            switch (operand)
            {
                case MirOperand.Copy copy:
                    return LoadPlace(copy.Place);
                case MirOperand.Move move:
                    return LoadPlace(new Place(move.Source));
                case MirOperand.ConstInt32 constant:
                    return constant.Value.ToString(CultureInfo.InvariantCulture);
                case MirOperand.ConstBool constant:
                    return constant.Value ? "true" : "false";
                default:
                    throw new InvalidOperationException($"Unknown operand {operand.GetType().Name}.");
            }
        }

        private string LoadPlace(Place place)
        {
            var type = TypeOf(place);
            string value = Compute($"load {StorageTypeName(type)}, ptr {Address(place)}");
            return type == MirType.Bool ? Compute($"icmp ne i8 {value}, 0") : value;
        }

        private void Store(Place place, string value) => Store(TypeOf(place), Address(place), value);

        private void Store(MirType type, string address, string value)
        {
            string stored = type == MirType.Bool ? Compute($"zext i1 {value} to i8") : value;
            text.Append($"  store {StorageTypeName(type)} {stored}, ptr {address}\n");
        }

        private string Address(Place place)
        {
            if (place is { Field: null, IsReferent: false })
            {
                return Slot(place.Root);
            }

            string target = Compute($"load ptr, ptr {Slot(place.Root)}");
            return place.Field is { } field
                ? Compute($"getelementptr {ClassName(ClassOf(place.Root))}, ptr {target}, i32 0, i32 {field.Index}")
                : target;
        }

        private string Compute(string instruction)
        {
            string register = NewRegister();
            text.Append($"  {register} = {instruction}\n");
            return register;
        }

        private void EmitStatement(MirStatement statement)
        {
            switch (statement)
            {
                case MirStatement.Assign assign:
                    Store(assign.Destination, EmitRvalue(assign.Value));
                    break;
                case MirStatement.Drop drop:
                    string instance = LoadPlace(new Place(drop.Owner));
                    text.Append($"  call void @free(ptr {instance})\n");
                    break;
                case MirStatement.StorageDead:
                    break; // A reference owns nothing, so the end of its loan needs no code.
                default:
                    throw new InvalidOperationException($"Unknown statement {statement.GetType().Name}.");
            }
        }

        private string EmitRvalue(MirRvalue value)
        {
            switch (value)
            {
                case MirRvalue.Use use:
                    return Load(use.Operand);

                case MirRvalue.Allocate allocate:
                    // The address of element 1 of an array at null is the size, including padding.
                    string type = ClassName(program.Classes[allocate.Class.Index]);
                    string size = $"ptrtoint (ptr getelementptr ({type}, ptr null, i32 1) to i64)";
                    return Compute($"call ptr @safesharp_allocate(i64 {size})");

                case MirRvalue.Borrow borrow:
                    return Address(borrow.Place);

                case MirRvalue.Unary unary:
                    string operand = Load(unary.Operand);
                    return unary.Operator switch
                    {
                        MirUnaryOperator.Negate => Compute($"sub i32 0, {operand}"),
                        MirUnaryOperator.Not => Compute($"xor i1 {operand}, true"),
                        _ => throw new InvalidOperationException($"Unknown operator {unary.Operator}."),
                    };

                case MirRvalue.Binary binary:
                    string operandType = TypeName(TypeOf(binary.Left));
                    string left = Load(binary.Left);
                    string right = Load(binary.Right);
                    string instruction = binary.Operator switch
                    {
                        MirBinaryOperator.Add => "add",
                        MirBinaryOperator.Subtract => "sub",
                        MirBinaryOperator.Multiply => "mul",
                        MirBinaryOperator.Equal => "icmp eq",
                        MirBinaryOperator.NotEqual => "icmp ne",
                        MirBinaryOperator.LessThan => "icmp slt",
                        MirBinaryOperator.LessThanOrEqual => "icmp sle",
                        MirBinaryOperator.GreaterThan => "icmp sgt",
                        MirBinaryOperator.GreaterThanOrEqual => "icmp sge",
                        _ => throw new InvalidOperationException($"Unknown operator {binary.Operator}."),
                    };
                    return Compute($"{instruction} {operandType} {left}, {right}");

                default:
                    throw new InvalidOperationException($"Unknown rvalue {value.GetType().Name}.");
            }
        }

        private void EmitTerminator(MirTerminator terminator)
        {
            switch (terminator)
            {
                case MirTerminator.Goto jump:
                    text.Append($"  br label %{jump.Target}\n");
                    break;

                case MirTerminator.CondBranch branch:
                    string condition = Load(branch.Condition);
                    text.Append($"  br i1 {condition}, label %{branch.IfTrue}, label %{branch.IfFalse}\n");
                    break;

                case MirTerminator.Call call:
                    var callee = program.Methods[call.Callee.Index];
                    string arguments = string.Join(", ", call.Arguments.Select(a => $"{TypeName(TypeOf(a))} {Load(a)}").ToArray());
                    string invoke = $"call {TypeName(callee.ReturnType)} {Symbol(callee)}({arguments})";
                    if (call.Destination is { } destination)
                    {
                        Store(destination, Compute(invoke));
                    }
                    else
                    {
                        text.Append($"  {invoke}\n");
                    }

                    text.Append($"  br label %{call.Next}\n");
                    break;

                case MirTerminator.Return when method.ReturnType == MirType.Void:
                    text.Append("  ret void\n");
                    break;

                case MirTerminator.Return:
                    string result = LoadPlace(new Place(LocalId.Return));
                    text.Append($"  ret {TypeName(method.ReturnType)} {result}\n");
                    break;

                default:
                    throw new InvalidOperationException($"Unknown terminator {terminator.GetType().Name}.");
            }
        }
    }
}

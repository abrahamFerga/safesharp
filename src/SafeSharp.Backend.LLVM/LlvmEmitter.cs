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

    /// <summary>The exit status of a program that ends with a failure, see ADR-0007.</summary>
    public const int FailureStatus = 134;

    /// <summary>The largest length that .NET supports for an array of ints.</summary>
    private const int MaxArrayLength = 0x7FFF_FFC7;

    /// <summary>The address of the elements and their number. The length is not in memory, so no store can change it.</summary>
    private const string ArrayType = "{ ptr, i32 }";

    private const string IndexOutOfRange = "safesharp: array index out of range\n";
    private const string NegativeLength = "safesharp: negative array length\n";
    private const string OutOfMemory = "safesharp: out of memory\n";

    /// <summary>
    /// Heap memory comes from the C runtime. calloc provides the zero initialization of C#. A failure ends the program;
    /// the loop after each one keeps the block terminated without assuming that _exit does not return. The index is
    /// compared as unsigned, so that a negative one is above every length.
    /// </summary>
    private static readonly string RuntimeFunctions = $$"""

        @safesharp_index_out_of_range = private constant [{{IndexOutOfRange.Length}} x i8] c{{Quote(IndexOutOfRange)}}
        @safesharp_negative_length = private constant [{{NegativeLength.Length}} x i8] c{{Quote(NegativeLength)}}
        @safesharp_out_of_memory = private constant [{{OutOfMemory.Length}} x i8] c{{Quote(OutOfMemory)}}

        declare ptr @calloc(i64, i64)
        declare void @free(ptr)
        declare i32 @_write(i32, ptr, i32)
        declare void @_exit(i32)

        define internal void @safesharp_fail(ptr %message, i32 %length) {
        entry:
          %written = call i32 @_write(i32 2, ptr %message, i32 %length)
          br label %exit
        exit:
          call void @_exit(i32 {{FailureStatus}})
          br label %exit
        }

        define internal ptr @safesharp_allocate(i64 %size) {
        entry:
          %object = call ptr @calloc(i64 1, i64 %size)
          %failed = icmp eq ptr %object, null
          br i1 %failed, label %out_of_memory, label %done
        out_of_memory:
          call void @safesharp_fail(ptr @safesharp_out_of_memory, i32 {{OutOfMemory.Length}})
          br label %out_of_memory
        done:
          ret ptr %object
        }

        define internal {{ArrayType}} @safesharp_allocate_array(i32 %length) {
        entry:
          %negative = icmp slt i32 %length, 0
          br i1 %negative, label %invalid, label %check_maximum
        invalid:
          call void @safesharp_fail(ptr @safesharp_negative_length, i32 {{NegativeLength.Length}})
          br label %invalid
        check_maximum:
          %excessive = icmp sgt i32 %length, {{MaxArrayLength}}
          br i1 %excessive, label %out_of_memory, label %allocate
        out_of_memory:
          call void @safesharp_fail(ptr @safesharp_out_of_memory, i32 {{OutOfMemory.Length}})
          br label %out_of_memory
        allocate:
          %count = zext i32 %length to i64
          %bytes = mul i64 %count, 4
          %empty = icmp eq i64 %bytes, 0
          %size = select i1 %empty, i64 1, i64 %bytes
          %elements = call ptr @safesharp_allocate(i64 %size)
          %address = insertvalue {{ArrayType}} zeroinitializer, ptr %elements, 0
          %array = insertvalue {{ArrayType}} %address, i32 %length, 1
          ret {{ArrayType}} %array
        }

        define internal ptr @safesharp_element({{ArrayType}} %array, i32 %index) {
        entry:
          %length = extractvalue {{ArrayType}} %array, 1
          %valid = icmp ult i32 %index, %length
          br i1 %valid, label %done, label %invalid
        invalid:
          call void @safesharp_fail(ptr @safesharp_index_out_of_range, i32 {{IndexOutOfRange.Length}})
          br label %invalid
        done:
          %elements = extractvalue {{ArrayType}} %array, 0
          %offset = zext i32 %index to i64
          %element = getelementptr i32, ptr %elements, i64 %offset
          ret ptr %element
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
        }

        if (program.Methods.SelectMany(m => m.Locals).Any(l => l.Type.IsOwner))
        {
            text.Append(RuntimeFunctions.ReplaceLineEndings("\n"));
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
        MirTypeKind.Array => ArrayType,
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
                : place.Index is not null ? MirType.Int32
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
            if (place is { IsOwned: false, IsReferent: false })
            {
                return Slot(place.Root);
            }

            if (place.Index is { } index)
            {
                string array = LoadPlace(new Place(place.Root));
                return Compute($"call ptr @safesharp_element({ArrayType} {array}, i32 {LoadPlace(new Place(index))})");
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
                    if (TypeOf(new Place(drop.Owner)) == MirType.Int32Array)
                    {
                        instance = Compute($"extractvalue {ArrayType} {instance}, 0");
                    }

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

                case MirRvalue.AllocateArray allocate:
                    return Compute($"call {ArrayType} @safesharp_allocate_array(i32 {Load(allocate.Length)})");

                case MirRvalue.ArrayLength length:
                    string measured = LoadPlace(new Place(length.Array));
                    return Compute($"extractvalue {ArrayType} {measured}, 1");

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

using System.Globalization;
using System.Text;
using SafeSharp.IR;

namespace SafeSharp.Backend.LLVM;

/// <summary>
/// Emits textual LLVM IR. Integer arithmetic is emitted without nsw/nuw because C# wraps by default, floating-point
/// arithmetic without fast-math flags, and no pointer or function attributes are emitted: none has been justified yet.
/// In particular, mustprogress must never be added, because C# permits side-effect-free infinite loops.
/// </summary>
public static class LlvmEmitter
{
    public const string TargetTriple = "x86_64-pc-windows-msvc";

    /// <summary>Layout of <see cref="TargetTriple"/> in LLVM 19.1; a test compares it with the installed tools.</summary>
    public const string DataLayout = "e-m:w-p270:32:32-p271:32:32-p272:64:64-i64:64-i128:128-f80:128-n8:16:32:64-S128";

    /// <summary>The exit status of a program that ends with a failure, see ADR-0007.</summary>
    public const int FailureStatus = 134;

    public static string Emit(VerifiedMirProgram verified, string sourceFileName)
    {
        var program = verified.Program;
        var module = new Module(program);
        foreach (var type in program.Classes.Where(c => !c.IsStruct))
        {
            module.EmitDropFunction(type);
        }

        foreach (var method in program.Methods)
        {
            new MethodEmitter(module, method).Emit();
        }

        module.EmitMain();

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
                var fields = type.Fields.IsEmpty ? ["i8"] : type.Fields.Select(f => module.StorageTypeName(f.Type));
                text.Append($"{ClassName(type)} = type {{ {string.Join(", ", fields)} }}\n");
            }
        }

        module.Runtime.Emit(text);
        module.EmitStrings(text);
        return text.Append(module.Functions).ToString();
    }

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

    /// <summary>What the functions of a program share.</summary>
    private sealed class Module(MirProgram program)
    {
        private readonly Dictionary<string, int> _strings = new(StringComparer.Ordinal);
        private readonly List<string> _stringsInOrder = [];

        public MirProgram Program => program;

        public LlvmRuntime Runtime { get; } = new();

        public StringBuilder Functions { get; } = new();

        public MirClass ClassOf(MirType type) => program.Classes[type.Class.Index];

        /// <summary>The type of a value in a register.</summary>
        public string TypeName(MirType type) => type.Kind switch
        {
            MirTypeKind.Void => "void",
            MirTypeKind.Bool => "i1",
            MirTypeKind.Single => "float",
            MirTypeKind.Double => "double",
            MirTypeKind.String => LlvmRuntime.StringType,
            MirTypeKind.Array => LlvmRuntime.ArrayType,
            MirTypeKind.Struct => ClassName(ClassOf(type)),
            MirTypeKind.Owner or MirTypeKind.SharedReference or MirTypeKind.ExclusiveReference => "ptr",
            _ when type.IsInteger => $"i{type.Bits}",
            _ => throw new InvalidOperationException($"Unknown type {type}."),
        };

        /// <summary>
        /// The type of a value in memory and in a struct. A bool occupies a whole byte that is 0 or 1, so that a
        /// reference can refer to any of them.
        /// </summary>
        public string StorageTypeName(MirType type) => type == MirType.Bool ? "i8" : TypeName(type);

        /// <summary>The address of element 1 of an array at null is the size, including padding.</summary>
        public string SizeOf(MirType type)
        {
            string name = type.Kind == MirTypeKind.Owner ? ClassName(ClassOf(type)) : StorageTypeName(type);
            return $"ptrtoint (ptr getelementptr ({name}, ptr null, i32 1) to i64)";
        }

        public string StringConstant(string value)
        {
            if (!_strings.TryGetValue(value, out int id))
            {
                id = _stringsInOrder.Count;
                _strings.Add(value, id);
                _stringsInOrder.Add(value);
            }

            return $"{{ ptr @text.{id}, i32 {value.Length} }}";
        }

        public void EmitStrings(StringBuilder text)
        {
            for (int i = 0; i < _stringsInOrder.Count; i++)
            {
                string characters = string.Join(", ", _stringsInOrder[i].Select(c => $"i16 {(int)c}"));
                text.Append(i == 0 ? "\n" : "").Append($"@text.{i} = private constant [{_stringsInOrder[i].Length} x i16] [{characters}]\n");
            }
        }

        /// <summary>A function that frees an object and everything that it owns. Other classes only need free.</summary>
        public void EmitDropFunction(MirClass type)
        {
            if (!OwnsMore(type))
            {
                return;
            }

            Functions.Append($"\ndefine internal void {DropFunction(type)}(ptr %object) {{\nentry:\n");
            for (int i = 0; i < type.Fields.Length; i++)
            {
                var field = type.Fields[i].Type;
                if (field.IsOwner)
                {
                    Functions.Append($"  %address{i} = getelementptr {ClassName(type)}, ptr %object, i32 0, i32 {i}\n");
                    Functions.Append($"  %owner{i} = load {TypeName(field)}, ptr %address{i}\n");
                    EmitDrop(field, $"%owner{i}", $"%elements{i}");
                }
            }

            Functions.Append($"  call void {Runtime.Use(LlvmRuntime.Free)}(ptr %object)\n  ret void\n}}\n");
        }

        /// <param name="register">A free register name, for arrays.</param>
        public void EmitDrop(MirType type, string owner, string register)
        {
            if (type.Kind == MirTypeKind.Array)
            {
                Functions.Append($"  {register} = extractvalue {LlvmRuntime.ArrayType} {owner}, 0\n");
                owner = register;
            }

            string function = type.Kind == MirTypeKind.Owner && OwnsMore(ClassOf(type)) ? DropFunction(ClassOf(type)) : Runtime.Use(LlvmRuntime.Free);
            Functions.Append($"  call void {function}(ptr {owner})\n");
        }

        public void EmitMain()
        {
            var entryPoint = program.Methods[program.EntryPoint.Index];
            Functions.Append("\ndefine i32 @main() {\nentry:\n");
            if (Runtime.IsUsed(LlvmRuntime.SetBinaryMode))
            {
                Functions.Append($"  call void {Runtime.Use(LlvmRuntime.SetBinaryMode)}()\n");
            }

            Functions.Append(entryPoint.ReturnType == MirType.Void
                ? $"  call void {Symbol(entryPoint)}()\n  ret i32 0\n}}\n"
                : $"  %status = call i32 {Symbol(entryPoint)}()\n  ret i32 %status\n}}\n");
        }

        private static bool OwnsMore(MirClass type) => type.Fields.Any(f => f.Type.IsOwner);

        /// <summary>No method name contains a space before its first '('.</summary>
        private static string DropFunction(MirClass type) => "@" + Quote($"drop {type.Name}");
    }

    private sealed class MethodEmitter(Module module, MirMethod method)
    {
        private readonly StringBuilder _text = module.Functions;
        private int _nextRegister;

        public void Emit()
        {
            var parameters = method.Locals.Skip(1).Take(method.ParameterCount).ToArray();
            string signature = string.Join(", ", parameters.Select(p => $"{module.TypeName(p.Type)} %arg{p.Id.Index}"));
            _text.Append($"\ndefine internal {module.TypeName(method.ReturnType)} {Symbol(method)}({signature}) {{\nentry:\n");
            foreach (var local in method.Locals.Where(l => l.Type != MirType.Void))
            {
                _text.Append($"  {Slot(local.Id)} = alloca {module.StorageTypeName(local.Type)}\n");
            }

            foreach (var parameter in parameters)
            {
                Store(parameter.Type, Slot(parameter.Id), $"%arg{parameter.Id.Index}");
            }

            _text.Append("  br label %bb0\n");
            for (int i = 0; i < method.Blocks.Length; i++)
            {
                _text.Append($"bb{i}:\n");
                foreach (var statement in method.Blocks[i].Statements)
                {
                    EmitStatement(statement);
                }

                EmitTerminator(method.Blocks[i].Terminator);
            }

            _text.Append("}\n");
        }

        private static string Slot(LocalId local) => $"%local{local.Index}";

        private string NewRegister() => $"%r{_nextRegister++}";

        private string Compute(string instruction)
        {
            string register = NewRegister();
            _text.Append($"  {register} = {instruction}\n");
            return register;
        }

        private string CallRuntime(string type, string function, string arguments) =>
            Compute($"call {type} {module.Runtime.Use(function)}({arguments})");

        private void CallRuntime(string function, string arguments) =>
            _text.Append($"  call void {module.Runtime.Use(function)}({arguments})\n");

        private MirType TypeOf(LocalId local) => method.Locals[local.Index].Type;

        private MirType TypeOf(MirOperand operand) => operand switch
        {
            MirOperand.Copy copy => copy.Place.Path.Aggregate(TypeOf(copy.Place.Root), Project),
            MirOperand.Move move => TypeOf(move.Source),
            MirOperand.ConstInteger constant => constant.Type,
            MirOperand.ConstFloating constant => constant.Type,
            MirOperand.ConstBool => MirType.Bool,
            MirOperand.ConstString => MirType.String,
            MirOperand.ConstZero constant => constant.Type,
            _ => throw new InvalidOperationException($"Unknown operand {operand.GetType().Name}."),
        };

        private MirType Project(MirType type, MirProjection projection) => projection switch
        {
            MirProjection.Field field => module.ClassOf(type).Fields[field.Id.Index].Type,
            MirProjection.Index when type == MirType.String => MirType.Char,
            _ => type.Element ?? throw new InvalidOperationException($"{type} has no {projection}."),
        };

        /// <summary>
        /// Computes the address of a place. Checks its indexes on the way, so there is no address of an element that does
        /// not exist.
        /// </summary>
        private (string Address, MirType Type) Locate(Place place)
        {
            string address = Slot(place.Root);
            var type = TypeOf(place.Root);
            foreach (var projection in place.Path)
            {
                switch (projection)
                {
                    case MirProjection.Referent:
                        address = Compute($"load ptr, ptr {address}");
                        break;

                    case MirProjection.Field field:
                        string container = type.Kind == MirTypeKind.Owner ? Compute($"load ptr, ptr {address}") : address;
                        address = Compute($"getelementptr {ClassName(module.ClassOf(type))}, ptr {container}, i32 0, i32 {field.Id.Index}");
                        break;

                    case MirProjection.Index index:
                        string elementType = module.StorageTypeName(Project(type, projection));
                        string array = Compute($"load {module.TypeName(type)}, ptr {address}");
                        string elements = Compute($"extractvalue {module.TypeName(type)} {array}, 0");
                        string length = Compute($"extractvalue {module.TypeName(type)} {array}, 1");
                        string position = Compute($"load i32, ptr {Slot(index.Local)}");
                        string offset = CallRuntime("i64", LlvmRuntime.CheckIndex, $"i32 {length}, i32 {position}");
                        address = Compute($"getelementptr {elementType}, ptr {elements}, i64 {offset}");
                        break;

                    default:
                        throw new InvalidOperationException($"Unknown projection {projection}.");
                }

                type = Project(type, projection);
            }

            return (address, type);
        }

        /// <summary>Returns a register or constant, without its type.</summary>
        private string Load(MirOperand operand) => operand switch
        {
            MirOperand.Copy copy => Load(copy.Place),
            MirOperand.Move move => Load(new Place(move.Source)),
            MirOperand.ConstInteger constant => ToLiteral(constant),
            MirOperand.ConstFloating constant => ToLiteral(constant),
            MirOperand.ConstBool constant => constant.Value ? "true" : "false",
            MirOperand.ConstString constant => module.StringConstant(constant.Value),
            MirOperand.ConstZero => "zeroinitializer",
            _ => throw new InvalidOperationException($"Unknown operand {operand.GetType().Name}."),
        };

        private string LoadWithType(MirOperand operand) => $"{module.TypeName(TypeOf(operand))} {Load(operand)}";

        /// <summary>LLVM integers have no sign; the signed number with the same bits is the shortest form.</summary>
        private static string ToLiteral(MirOperand.ConstInteger constant)
        {
            int unused = 64 - constant.Type.Bits;
            return (constant.Value << unused >> unused).ToString(CultureInfo.InvariantCulture);
        }

        /// <summary>The bits of a double, which LLVM also expects for a float.</summary>
        private static string ToLiteral(MirOperand.ConstFloating constant) =>
            $"0x{BitConverter.DoubleToInt64Bits(constant.Value).ToString("X16", CultureInfo.InvariantCulture)}";

        private string Load(Place place)
        {
            var (address, type) = Locate(place);
            string value = Compute($"load {module.StorageTypeName(type)}, ptr {address}");
            return FromStorage(type, value);
        }

        private void Store(Place place, string value)
        {
            var (address, type) = Locate(place);
            Store(type, address, value);
        }

        private void Store(MirType type, string address, string value)
        {
            string stored = ToStorage(type, value); // Can emit an instruction itself.
            _text.Append($"  store {module.StorageTypeName(type)} {stored}, ptr {address}\n");
        }

        private string ToStorage(MirType type, string value) => type == MirType.Bool ? Compute($"zext i1 {value} to i8") : value;

        private string FromStorage(MirType type, string value) => type == MirType.Bool ? Compute($"icmp ne i8 {value}, 0") : value;

        private void EmitStatement(MirStatement statement)
        {
            switch (statement)
            {
                case MirStatement.Assign assign:
                    Store(assign.Destination, EmitRvalue(assign.Value));
                    break;

                case MirStatement.Replace replace:
                    string value = Load(replace.Value);
                    var (address, type) = Locate(replace.Destination);
                    string previous = Compute($"load {module.TypeName(type)}, ptr {address}");
                    Store(type, address, value);
                    module.EmitDrop(type, previous, NewRegister());
                    break;

                case MirStatement.CheckIndex check:
                    Locate(check.Place);
                    break;

                case MirStatement.Write write:
                    EmitWrite(write.Value);
                    break;

                case MirStatement.Drop drop:
                    string owner = Load(new Place(drop.Owner));
                    module.EmitDrop(TypeOf(drop.Owner), owner, NewRegister());
                    break;

                case MirStatement.StorageDead:
                    break; // A reference owns nothing, so the end of its loan needs no code.

                default:
                    throw new InvalidOperationException($"Unknown statement {statement.GetType().Name}.");
            }
        }

        private void EmitWrite(MirOperand operand)
        {
            var type = TypeOf(operand);
            string value = Load(operand);
            switch (type.Kind)
            {
                case MirTypeKind.Bool:
                    CallRuntime(LlvmRuntime.WriteBool, $"i1 {value}");
                    break;
                case MirTypeKind.Char:
                    CallRuntime(LlvmRuntime.WriteCharacter, $"i16 {value}");
                    break;
                case MirTypeKind.String:
                    CallRuntime(LlvmRuntime.WriteText, $"{LlvmRuntime.StringType} {value}");
                    break;
                default:
                    string wide = EmitConversion(value, type, type.IsSigned ? MirType.Int64 : MirType.UInt64);
                    CallRuntime(type.IsSigned ? LlvmRuntime.WriteSigned : LlvmRuntime.WriteUnsigned, $"i64 {wide}");
                    break;
            }
        }

        private string EmitRvalue(MirRvalue value)
        {
            switch (value)
            {
                case MirRvalue.Use use:
                    return Load(use.Operand);

                case MirRvalue.Construct construct:
                    return EmitConstruct(construct);

                case MirRvalue.AllocateArray allocate:
                    string requested = Load(allocate.Length);
                    return CallRuntime(LlvmRuntime.ArrayType, LlvmRuntime.AllocateArray, $"i32 {requested}, i64 {module.SizeOf(allocate.Element)}");

                case MirRvalue.LengthOf length:
                    string measured = Load(length.Place);
                    return Compute($"extractvalue {LlvmRuntime.ArrayType} {measured}, 1");

                case MirRvalue.Borrow borrow:
                    return Locate(borrow.Place).Address;

                case MirRvalue.Convert convert:
                    return EmitConversion(Load(convert.Operand), TypeOf(convert.Operand), convert.Type);

                case MirRvalue.ReadInput:
                    return CallRuntime("i32", LlvmRuntime.ReadInput, "");

                case MirRvalue.Unary unary:
                    return EmitUnary(unary.Operator, TypeOf(unary.Operand), Load(unary.Operand));

                case MirRvalue.Binary binary:
                    string left = Load(binary.Left);
                    string right = Load(binary.Right);
                    return EmitBinary(binary.Operator, TypeOf(binary.Left), left, right);

                default:
                    throw new InvalidOperationException($"Unknown rvalue {value.GetType().Name}.");
            }
        }

        private string EmitConstruct(MirRvalue.Construct construct)
        {
            var type = module.Program.Classes[construct.Class.Index];
            string[] values = [.. construct.Fields.Select(Load)];
            string result = type.IsStruct
                ? "zeroinitializer"
                : CallRuntime("ptr", LlvmRuntime.Allocate, $"i64 {module.SizeOf(MirType.Owner(type.Id))}");
            for (int i = 0; i < values.Length; i++)
            {
                var field = type.Fields[i].Type;
                if (type.IsStruct)
                {
                    string stored = ToStorage(field, values[i]);
                    result = Compute($"insertvalue {ClassName(type)} {result}, {module.StorageTypeName(field)} {stored}, {i}");
                }
                else
                {
                    string address = Compute($"getelementptr {ClassName(type)}, ptr {result}, i32 0, i32 {i}");
                    Store(field, address, values[i]);
                }
            }

            return result;
        }

        private string EmitConversion(string value, MirType from, MirType to)
        {
            string fromName = module.TypeName(from);
            string toName = module.TypeName(to);
            if (from.IsFloating && to.IsInteger)
            {
                // Out of range, the plain instructions return poison.
                string sign = to.IsSigned ? "s" : "u";
                string suffix = from == MirType.Single ? "f32" : "f64";
                return Compute($"call {toName} @llvm.fpto{sign}i.sat.{toName}.{suffix}({fromName} {value})");
            }

            string? instruction = (from.IsInteger, to.IsInteger) switch
            {
                (true, true) when from.Bits < to.Bits => from.IsSigned ? "sext" : "zext",
                (true, true) => from.Bits > to.Bits ? "trunc" : null,
                (true, false) => from.IsSigned ? "sitofp" : "uitofp",
                _ => from == to ? null : to == MirType.Double ? "fpext" : "fptrunc",
            };
            return instruction is null ? value : Compute($"{instruction} {fromName} {value} to {toName}");
        }

        private string EmitUnary(MirUnaryOperator @operator, MirType type, string operand)
        {
            string name = module.TypeName(type);
            return Compute(@operator switch
            {
                MirUnaryOperator.Negate when type.IsFloating => $"fneg {name} {operand}",
                MirUnaryOperator.Negate => $"sub {name} 0, {operand}",
                MirUnaryOperator.Not => $"xor i1 {operand}, true",
                MirUnaryOperator.Complement => $"xor {name} {operand}, -1",
                MirUnaryOperator.SquareRoot => $"call double @llvm.sqrt.f64(double {operand})",
                _ => throw new InvalidOperationException($"Unknown operator {@operator}."),
            });
        }

        /// <param name="type">Of the left operand.</param>
        private string EmitBinary(MirBinaryOperator @operator, MirType type, string left, string right)
        {
            string name = module.TypeName(type);
            if (type == MirType.String)
            {
                string equal = CallRuntime("i1", LlvmRuntime.AreEqual, $"{name} {left}, {name} {right}");
                return @operator == MirBinaryOperator.Equal ? equal : Compute($"xor i1 {equal}, true");
            }

            if (type.IsFloating)
            {
                return Compute($"{FloatingInstruction(@operator)} {name} {left}, {right}");
            }

            if (@operator is MirBinaryOperator.Divide or MirBinaryOperator.Remainder)
            {
                if (type.IsSigned)
                {
                    CallRuntime(type.Bits == 32 ? LlvmRuntime.CheckDivision32 : LlvmRuntime.CheckDivision64, $"{name} {left}, {name} {right}");
                }
                else
                {
                    string isZero = Compute($"icmp eq {name} {right}, 0");
                    CallRuntime(LlvmRuntime.CheckDivisor, $"i1 {isZero}");
                }
            }
            else if (@operator is MirBinaryOperator.ShiftLeft or MirBinaryOperator.ShiftRight or MirBinaryOperator.UnsignedShiftRight)
            {
                // A larger count would give poison; C# only uses its lowest bits.
                right = EmitConversion(Compute($"and i32 {right}, {type.Bits - 1}"), MirType.UInt32, type.Bits == 64 ? MirType.UInt64 : MirType.UInt32);
            }

            return Compute($"{IntegerInstruction(@operator, type.IsSigned)} {name} {left}, {right}");
        }

        /// <summary>Every comparison with NaN is false, except for "not equal".</summary>
        private static string FloatingInstruction(MirBinaryOperator @operator) => @operator switch
        {
            MirBinaryOperator.Add => "fadd",
            MirBinaryOperator.Subtract => "fsub",
            MirBinaryOperator.Multiply => "fmul",
            MirBinaryOperator.Divide => "fdiv",
            MirBinaryOperator.Remainder => "frem",
            MirBinaryOperator.Equal => "fcmp oeq",
            MirBinaryOperator.NotEqual => "fcmp une",
            MirBinaryOperator.LessThan => "fcmp olt",
            MirBinaryOperator.LessThanOrEqual => "fcmp ole",
            MirBinaryOperator.GreaterThan => "fcmp ogt",
            MirBinaryOperator.GreaterThanOrEqual => "fcmp oge",
            _ => throw new InvalidOperationException($"Unknown operator {@operator}."),
        };

        /// <summary>Also for bool, of which only the operators without a sign are possible.</summary>
        private static string IntegerInstruction(MirBinaryOperator @operator, bool isSigned) => @operator switch
        {
            MirBinaryOperator.Add => "add",
            MirBinaryOperator.Subtract => "sub",
            MirBinaryOperator.Multiply => "mul",
            MirBinaryOperator.Divide => isSigned ? "sdiv" : "udiv",
            MirBinaryOperator.Remainder => isSigned ? "srem" : "urem",
            MirBinaryOperator.And => "and",
            MirBinaryOperator.Or => "or",
            MirBinaryOperator.Xor => "xor",
            MirBinaryOperator.ShiftLeft => "shl",
            MirBinaryOperator.ShiftRight => isSigned ? "ashr" : "lshr",
            MirBinaryOperator.UnsignedShiftRight => "lshr",
            MirBinaryOperator.Equal => "icmp eq",
            MirBinaryOperator.NotEqual => "icmp ne",
            MirBinaryOperator.LessThan => isSigned ? "icmp slt" : "icmp ult",
            MirBinaryOperator.LessThanOrEqual => isSigned ? "icmp sle" : "icmp ule",
            MirBinaryOperator.GreaterThan => isSigned ? "icmp sgt" : "icmp ugt",
            MirBinaryOperator.GreaterThanOrEqual => isSigned ? "icmp sge" : "icmp uge",
            _ => throw new InvalidOperationException($"Unknown operator {@operator}."),
        };

        private void EmitTerminator(MirTerminator terminator)
        {
            switch (terminator)
            {
                case MirTerminator.Goto jump:
                    _text.Append($"  br label %{jump.Target}\n");
                    break;

                case MirTerminator.CondBranch branch:
                    string condition = Load(branch.Condition);
                    _text.Append($"  br i1 {condition}, label %{branch.IfTrue}, label %{branch.IfFalse}\n");
                    break;

                case MirTerminator.Call call:
                    var callee = module.Program.Methods[call.Callee.Index];
                    string arguments = string.Join(", ", call.Arguments.Select(LoadWithType).ToArray());
                    string invoke = $"call {module.TypeName(callee.ReturnType)} {Symbol(callee)}({arguments})";
                    if (call.Destination is { } destination)
                    {
                        Store(destination, Compute(invoke));
                    }
                    else
                    {
                        _text.Append($"  {invoke}\n");
                    }

                    _text.Append($"  br label %{call.Next}\n");
                    break;

                case MirTerminator.Return when method.ReturnType == MirType.Void:
                    _text.Append("  ret void\n");
                    break;

                case MirTerminator.Return:
                    string result = Load(new Place(LocalId.Return));
                    _text.Append($"  ret {module.TypeName(method.ReturnType)} {result}\n");
                    break;

                default:
                    throw new InvalidOperationException($"Unknown terminator {terminator.GetType().Name}.");
            }
        }
    }
}

using System.Collections.Generic;
using System.Text;

namespace SafeSharp.MiddleEnd;

internal enum PieceCopy
{
    Characters,
    Character,
    Bool,
    Integer,
}

// A piece of a joined string whose length is known, and what stores its characters.
internal struct MeasuredPiece
{
    public PieceCopy Copy;
    public string? Length;

    // The address of the characters, or the value itself.
    public string? Value;
    public string? IsNegative;
}

// Writes the program as LLVM IR: LlvmEmitter.cs of the compiler, which explains why it writes what it writes. In short: no
// nsw, nuw or fast-math flags, and no attributes that promise LLVM anything.
internal sealed class Emitter
{
    // The address of the elements of an array or of the characters of a string, and their number.
    private const string ArrayType = "{ ptr, i32 }";
    private const string StringType = ArrayType;

    // What a new thread gets: what all of them share, the number of the thread, and a place for its handle.
    private const string ThreadStart = "{ ptr, i32, i64 }";
    private const int Bool = (int)TypeKind.Bool;
    private const int Text = (int)TypeKind.String;
    private const int UInt32 = (int)TypeKind.UInt32;
    private const int Int64 = (int)TypeKind.Int64;
    private const int UInt64 = (int)TypeKind.UInt64;

    private readonly Stack<Mir> _program = new();
    private readonly string _sourceName;
    private Runtime _runtime;
    private ClassGroups _groups;

    // The classes whose objects can be behind an interface. These start with the number of their class.
    private readonly HashSet<int> _numbered = new();

    // The functions of the module.
    private readonly StringBuilder _text = new();
    private readonly Dictionary<string, int> _strings = new();
    private readonly List<string> _stringsInOrder = new();
    private readonly Dictionary<string, int> _constantElements = new();
    private readonly List<string> _constantElementsInOrder = new();

    // The types of the elements of the arrays that are freed somewhere and whose elements must be freed too.
    private readonly List<int> _arrayDrops = new();
    private readonly Dictionary<string, int> _places = new();
    private readonly List<string> _placesInOrder = new();
    private bool _lendsNull;

    // The place that a failure of the current statement names.
    private int _span = -1;
    private MethodInfo _method;
    private int _nextRegister;

    private Mir Code => _program.Peek();

    // Requires a verified program, for which FindSharedValues has run.
    public Emitter(Mir program, string sourceName, bool isWindows)
    {
        bool hasThreads = false;
        foreach (var method in program.Methods)
        {
            hasThreads |= method.Trusted is TrustedKind.Parallel or TrustedKind.Started;
        }

        _sourceName = sourceName;
        _runtime = new Runtime(isWindows, hasThreads);
        _groups = new ClassGroups(in program);
        foreach (int type in program.Implementers)
        {
            _numbered.Add(type);
        }

        _program.Push(program);
        RuntimeTable.Fill(ref _runtime);
    }

    public string Emit()
    {
        EmitDropFunctions();
        for (int i = 0; i < Code.Methods.Count; i++)
        {
            var method = Code.Methods[i];
            _method = method;
            _nextRegister = 0;
            EmitMethod();
        }

        EmitMain();
        EmitArrayDropFunctions();

        var text = new StringBuilder();
        text.Append($"source_filename = {Quote(_sourceName)}\n");
        string mangling = _runtime.IsWindows ? "w" : "e";
        text.Append($"target datalayout = \"e-m:{mangling}-p270:32:32-p271:32:32-p272:64:64-i64:64-i128:128-f80:128-n8:16:32:64-S128\"\n");
        text.Append($"target triple = \"{(_runtime.IsWindows ? "x86_64-pc-windows-msvc" : "x86_64-unknown-linux-gnu")}\"\n");
        if (Code.Classes.Count > 0)
        {
            text.Append('\n');
            for (int i = 0; i < Code.Classes.Count; i++)
            {
                text.Append($"{ClassName(i)} = type {{ {FieldTypeNames(i)} }}\n");
            }
        }

        _runtime.Write(ref text);
        WriteStrings(ref text);
        WritePlaces(ref text);
        text.Append(_text.ToString());
        return _runtime.IsWindows ? text.ToString() : WithStackProbes(text.ToString());
    }

    // Gives every function of a Linux module the stack probes.
    private static string WithStackProbes(string module)
    {
        const string Definition = "define ";
        var text = new StringBuilder();
        int start = 0;
        int matched = 0;
        for (int i = 0; i < module.Length; i++)
        {
            char c = module[i];
            if (c == '\n')
            {
                start = i + 1;
                matched = 0;
            }
            else if (i - start == matched && matched < Definition.Length && c == Definition[matched])
            {
                matched++;
            }

            if (c == '{' && matched == Definition.Length && i + 1 < module.Length && module[i + 1] == '\n')
            {
                text.Append("#0 ");
            }

            text.Append(c);
        }

        return text.Append("\nattributes #0 = { \"probe-stack\"=\"inline-asm\" }\n").ToString();
    }

    private void WriteStrings(ref StringBuilder text)
    {
        for (int i = 0; i < _stringsInOrder.Count; i++)
        {
            string value = _stringsInOrder[i];
            text.Append(i == 0 ? "\n" : "").Append($"@text.{i} = private constant {TextBlock(value.Length)} {{ i64 0, [{value.Length} x i16] [");
            for (int c = 0; c < value.Length; c++)
            {
                text.Append(c == 0 ? "i16 " : ", i16 ").Append((int)value[c]);
            }

            text.Append("] }\n");
        }

        for (int i = 0; i < _constantElementsInOrder.Count; i++)
        {
            text.Append(i == 0 ? "\n" : "").Append($"@elements.{i} = private constant {_constantElementsInOrder[i]}\n");
        }

        if (_lendsNull)
        {
            text.Append($"\n@lent.null = private constant {ArrayType} zeroinitializer\n");
        }
    }

    // The address of the place that a failure names, or null. Methods of the library get it from their caller.
    private string At()
    {
        if (_method.IsOfLibrary)
        {
            return "%at";
        }

        if (_span < 0)
        {
            return "null";
        }

        var span = Code.Spans[_span];
        for (int i = 0; i < Code.Files.Count; i++)
        {
            var file = Code.Files[i];
            if (file.Path == span.File)
            {
                string place = $"{Code.Strings[file.Name]}:{span.StartLine}: ";
                if (!_places.TryGetValue(place, out int id))
                {
                    id = _placesInOrder.Count;
                    _places.Add(place, id);
                    _placesInOrder.Add(place);
                }

                return $"@place.{id}";
            }
        }

        return "null";
    }

    private void WritePlaces(ref StringBuilder text)
    {
        for (int i = 0; i < _placesInOrder.Count; i++)
        {
            string place = _placesInOrder[i];
            int length = Verifier.Bytes(place);
            text.Append(i == 0 ? "\n" : "").Append($"@place.{i} = private constant {{ i32, [{length} x i8] }} {{ i32 {length}, [{length} x i8] c{Quote(place)} }}\n");
        }
    }

    // A call of a method of the program or library, whose arguments have their types.
    private string CallOf(int method, string arguments)
    {
        string result = TypeName(Code.Methods[method].ReturnType);
        string symbol = Symbol(method);
        string at = !Code.Methods[method].IsOfLibrary ? "" : $"{(arguments.Length > 0 ? ", " : "")}ptr {At()}";
        return $"call {result} {symbol}({arguments}{at})";
    }

    // What the C runtime calls if the program wants its arguments is another function on Windows.
    private void EmitStartOfMain()
    {
        _text.Append(_runtime.IsUsed("arguments")
            ? $"\ndefine i32 @{(_runtime.IsWindows ? "wmain" : "main")}(i32 %count, ptr %arguments) {{\nentry:\n  store i32 %count, ptr @safesharp_arguments_length\n  store ptr %arguments, ptr @safesharp_arguments\n"
            : "\ndefine i32 @main() {\nentry:\n");
    }

    // The count of a string and its characters.
    private static string TextBlock(int length) => $"{{ i64, [{length} x i16] }}";

    private static string Quote(string value)
    {
        var quoted = new StringBuilder("\"");
        for (int i = 0; i < value.Length; i++)
        {
            int unit = value[i];
            bool isPair = unit is >= 0xD800 and < 0xDC00 && i + 1 < value.Length && value[i + 1] >= 0xDC00 && value[i + 1] < 0xE000;
            if (isPair)
            {
                i++;
                unit = 0x10000 + ((unit - 0xD800) << 10) + (value[i] - 0xDC00);
            }
            else if (unit is >= 0xD800 and < 0xE000)
            {
                unit = 0xFFFD;
            }

            if (unit < 0x80)
            {
                AppendByte(unit, ref quoted);
            }
            else if (unit < 0x800)
            {
                AppendByte(0xC0 | unit >> 6, ref quoted);
                AppendByte(0x80 | unit & 0x3F, ref quoted);
            }
            else
            {
                if (unit < 0x10000)
                {
                    AppendByte(0xE0 | unit >> 12, ref quoted);
                }
                else
                {
                    AppendByte(0xF0 | unit >> 18, ref quoted);
                    AppendByte(0x80 | unit >> 12 & 0x3F, ref quoted);
                }

                AppendByte(0x80 | unit >> 6 & 0x3F, ref quoted);
                AppendByte(0x80 | unit & 0x3F, ref quoted);
            }
        }

        return quoted.Append('"').ToString();
    }

    private static void AppendByte(int value, ref StringBuilder text)
    {
        if (value is >= 0x20 and < 0x7F and not '"' and not '\\')
        {
            text.Append((char)value);
        }
        else
        {
            text.Append('\\').Append(HexDigit(value >> 4)).Append(HexDigit(value & 15));
        }
    }

    private static char HexDigit(int value) => "0123456789ABCDEF"[value];

    private string ClassName(int type) => "%" + Quote(Code.Strings[Code.Classes[type].Name]);

    private string Symbol(int method) => "@" + Quote(Code.Strings[Code.Methods[method].Name]);

    private int ClassOf(int type) => Code.Types[type].Class;

    private int FieldType(int type, int field) => Code.Fields[Code.Classes[type].FirstField + field].Type;

    // The position of what the lock of an object needs, or of the number of its shares, after its fields.
    private int LockIndex(int type) => LinkIndex(type) + (_groups.IsRecursive(type) ? 1 : 0);

    // The number of a class in its objects. Never zero, as memory is where nothing was stored.
    private static int NumberOf(int type) => type + 1;

    // The position of a field in the memory of an object or struct.
    private int FieldIndex(int type, int field) => field + (_numbered.Contains(type) ? 1 : 0);

    // The position of what links the objects of a recursive class, after its fields.
    private int LinkIndex(int type) => FieldIndex(type, Code.Classes[type].FieldCount);

    // The type of a value in a register.
    private string TypeName(int type)
    {
        switch (Code.KindOf(type))
        {
            case TypeKind.Void:
                return "void";
            case TypeKind.Bool:
                return "i1";
            case TypeKind.Single:
                return "float";
            case TypeKind.Double:
                return "double";
            case TypeKind.String:
            case TypeKind.Array:
            case TypeKind.Slice:
                return ArrayType;
            case TypeKind.Nullable:
                return TypeName(Code.ElementOf(type)); // Null is an address of zero.
            case TypeKind.Struct:
                return ClassName(ClassOf(type));
            case TypeKind.SharedReference:
            case TypeKind.ExclusiveReference:
                return IsLentText(type) ? StringType : Code.IsSpan(type) ? ArrayType : "ptr";
            case TypeKind.Owner:
            case TypeKind.Shared:
            case TypeKind.Hold:
                return "ptr";
            default:
                return $"i{Code.BitsOf(type)}";
        }
    }

    // A shared reference to a string is the string itself, without a share (ADR-0042).
    private bool IsLentText(int type) => Code.KindOf(type) == TypeKind.SharedReference && Code.IsText(Code.ElementOf(type));

    // The type of a value in memory and in a struct. A bool occupies a whole byte that is 0 or 1.
    private string StorageTypeName(int type) => type == Bool ? "i8" : TypeName(type);

    private string FieldTypeNames(int type)
    {
        var info = Code.Classes[type];
        bool hasNumber = _numbered.Contains(type);
        if (info.FieldCount == 0 && !hasNumber)
        {
            return "i8"; // Objects without fields still need an allocation of their own.
        }

        var names = new StringBuilder(hasNumber ? "i32" : "");
        for (int i = 0; i < info.FieldCount; i++)
        {
            names.Append(i == 0 && !hasNumber ? "" : ", ").Append(StorageTypeName(FieldType(type, i)));
        }

        // The link is for the objects that a drop function still has to free.
        names.Append(_groups.IsRecursive(type) ? ", ptr" : "");
        if (info.IsLock)
        {
            names.Append(_runtime.IsWindows ? ", { ptr, ptr, i32 }" : ", { [5 x i64], [6 x i64], i64 }");
        }

        names.Append(info.IsShared ? ", i64" : "");
        return names.ToString();
    }

    // The address of element 1 of an array at null is the size, including padding.
    private string SizeOf(int type)
    {
        string name = Code.KindOf(type) is TypeKind.Owner or TypeKind.Shared ? ClassName(ClassOf(type)) : StorageTypeName(type);
        return $"ptrtoint (ptr getelementptr ({name}, ptr null, i32 1) to i64)";
    }

    private string StringConstant(string value)
    {
        if (!_strings.TryGetValue(value, out int id))
        {
            id = _stringsInOrder.Count;
            _strings.Add(value, id);
            _stringsInOrder.Add(value);
        }

        return $"{{ ptr getelementptr ({TextBlock(value.Length)}, ptr @text.{id}, i32 0, i32 1), i32 {value.Length} }}";
    }

    // The slice with these elements, which nothing can change: an LLVM constant with its type.
    private string ConstantElements(string elements, int length)
    {
        if (!_constantElements.TryGetValue(elements, out int id))
        {
            id = _constantElementsInOrder.Count;
            _constantElements.Add(elements, id);
            _constantElementsInOrder.Add(elements);
        }

        return $"{{ ptr @elements.{id}, i32 {length} }}";
    }

    // Whether freeing an object also frees something that it owns.
    private bool OwnsMore(int type)
    {
        if (Code.Classes[type].IsShared)
        {
            return true;
        }

        for (int i = 0; i < Code.Classes[type].FieldCount; i++)
        {
            if (Code.IsReleased(FieldType(type, i)))
            {
                return true;
            }
        }

        return false;
    }

    // No method name contains a space before its first '('.
    private string DropFunction(int type) => "@" + Quote($"drop {Code.Strings[Code.Classes[type].Name]}");

    private string PassOnFunction(int type) => "@" + Quote($"pass on {Code.Strings[Code.Classes[type].Name]}");

    private string ShareFunction(int type) => "@" + Quote($"share {Code.Strings[Code.Classes[type].Name]}");

    private string ArrayDropFunction(int element) => "@" + Quote($"drop {NameOf(element)}[]");

    private string NameOf(int type)
    {
        switch (Code.KindOf(type))
        {
            case TypeKind.Owner:
            case TypeKind.Shared:
            case TypeKind.Struct:
                return Code.Strings[Code.Classes[ClassOf(type)].Name];
            case TypeKind.Nullable:
                return $"{NameOf(Code.ElementOf(type))}?";
            case TypeKind.Array:
                return $"{NameOf(Code.ElementOf(type))}[]";
            case TypeKind.String:
                return "a string"; // Not the name of a class.
            default:
                return Names.Of(Code.KindOf(type));
        }
    }

    // Functions that free an object and everything that it owns, if there is an object. Classes without owners and strings only
    // need free.
    private void EmitDropFunctions()
    {
        for (int type = 0; type < Code.Classes.Count; type++)
        {
            if (Code.Classes[type].IsInterface)
            {
                EmitInterfaceFunction(type, false);
                if (_groups.FirstAround(type) >= 0)
                {
                    EmitInterfaceFunction(type, true);
                }
            }
            else if (Code.Classes[type].IsStruct)
            {
                int value = Code.TypeOfClass(TypeKind.Struct, type);
                if (Code.IsShared(value))
                {
                    EmitStructFunction(type, true);
                }

                if (Code.IsReleased(value))
                {
                    EmitStructFunction(type, false);
                }

                if (_groups.FirstAround(type) >= 0)
                {
                    EmitPassOnFunction(type);
                }
            }
            else if (!_groups.IsRecursive(type))
            {
                EmitDropFunction(type);
            }
            else if (_groups.First(type) == type)
            {
                EmitGroupDropFunction(type);
            }
        }
    }

    // A function that shares every string of a struct, or releases everything in it that must be released.
    private void EmitStructFunction(int type, bool isShare)
    {
        string name = isShare ? ShareFunction(type) : DropFunction(type);
        string typeName = ClassName(type);
        _text.Append($"\ndefine internal void {name}({typeName} %value) {{\nentry:\n");
        for (int i = 0; i < Code.Classes[type].FieldCount; i++)
        {
            int field = FieldType(type, i);
            if (Code.IsReleased(field))
            {
                _text.Append($"  %field{i} = extractvalue {typeName} %value, {i}\n");
                if (isShare)
                {
                    EmitShare(field, $"%field{i}");
                }
                else
                {
                    EmitDrop(field, $"%field{i}", $"%elements{i}");
                }
            }
        }

        _text.Append("  ret void\n}\n");
    }

    // Counts another share of a string or shared object, or of each of them in a struct.
    private void EmitShare(int type, string value)
    {
        if (Code.IsSharedObject(type))
        {
            string share = _runtime.Use("share_object");
            EmitCountAddress(ClassOf(Code.IsNullable(type) ? Code.ElementOf(type) : type), value, $"{value}.count");
            _text.Append($"  call void {share}(ptr {value}, ptr {value}.count)\n");
            return;
        }

        string name = Code.KindOf(type) == TypeKind.Struct ? ShareFunction(ClassOf(type)) : _runtime.Use("share_text");
        string typeName = Code.KindOf(type) == TypeKind.Struct ? TypeName(type) : StringType;
        _text.Append($"  call void {name}({typeName} {value})\n");
    }

    // The address of the number of shares of an object.
    private void EmitCountAddress(int type, string value, string register)
    {
        string typeName = ClassName(type);
        _text.Append($"  {register} = getelementptr {typeName}, ptr {value}, i32 0, i32 {LockIndex(type)}\n");
    }

    // Gives up a share of an object of a shared class. The result is the object if this was the last share, and otherwise null. For an
    // object of another class, it is the object.
    private string EmitRelease(int type, string value, string register)
    {
        if (!Code.Classes[type].IsShared)
        {
            return value;
        }

        string release = _runtime.Use("release_object");
        EmitCountAddress(type, value, $"{register}.count");
        _text.Append($"  {register} = call ptr {release}(ptr {value}, ptr {register}.count)\n");
        return register;
    }

    private void EmitDropFunction(int type)
    {
        if (!OwnsMore(type))
        {
            return;
        }

        string name = DropFunction(type);
        _text.Append($"\ndefine internal void {name}(ptr {(Code.Classes[type].IsShared ? "%share" : "%object")}) {{\nentry:\n");
        EmitRelease(type, "%share", "%object");
        _text.Append("  %missing = icmp eq ptr %object, null\n  br i1 %missing, label %done, label %free\nfree:\n");
        for (int i = 0; i < Code.Classes[type].FieldCount; i++)
        {
            int field = FieldType(type, i);
            if (Code.IsReleased(field))
            {
                string owner = EmitLoadOwner(type, "%object", i, $"{i}");
                EmitDrop(field, owner, $"%elements{i}");
            }
        }

        string free = _runtime.Use("free");
        _text.Append($"  call void {free}(ptr %object)\n  br label %done\ndone:\n  ret void\n}}\n");
    }

    // One function for a group of recursive classes, with one object of each as parameter. It keeps a list of the objects that it
    // still has to free for each class, so it needs neither recursion nor memory.
    private void EmitGroupDropFunction(int first)
    {
        string name = DropFunction(first);
        var members = MembersOf(first);
        bool hasStructs = false;
        var program = _program.Peek();
        foreach (int type in members)
        {
            for (int f = 0; f < program.Classes[type].FieldCount; f++)
            {
                hasStructs = hasStructs || _groups.LeadsBack(in program, FieldType(type, f), first);
            }
        }

        _text.Append($"\ndefine internal void {name}(");
        for (int i = 0; i < members.Count; i++)
        {
            _text.Append(i == 0 ? "" : ", ").Append($"ptr %object{i}");
        }

        _text.Append(") {\nentry:\n");
        if (hasStructs)
        {
            _text.Append($"  %pending = alloca [{members.Count} x ptr]\n"); // So that one address is enough for all lists.
        }

        for (int i = 0; i < members.Count; i++)
        {
            string list = hasStructs ? $"getelementptr ptr, ptr %pending, i32 {i}" : "alloca ptr";
            _text.Append($"  %pending{i} = {list}\n");
            string last = EmitRelease(members[i], $"%object{i}", $"%last{i}");
            _text.Append($"  store ptr {last}, ptr %pending{i}\n");
        }

        _text.Append("  br label %next0\n");
        for (int i = 0; i < members.Count; i++)
        {
            int type = members[i];
            string typeName = ClassName(type);
            int link = LinkIndex(type);
            _text.Append($"next{i}:\n  %current{i} = load ptr, ptr %pending{i}\n  %empty{i} = icmp eq ptr %current{i}, null\n");
            _text.Append($"  br i1 %empty{i}, label %next{i + 1}, label %free{i}\nfree{i}:\n");
            _text.Append($"  %link{i} = getelementptr {typeName}, ptr %current{i}, i32 0, i32 {link}\n");
            _text.Append($"  %rest{i} = load ptr, ptr %link{i}\n  store ptr %rest{i}, ptr %pending{i}\n");
            EmitPassOn(type, $"%current{i}", $"{i}.", false, in members);
            string free = _runtime.Use("free");
            _text.Append($"  call void {free}(ptr %current{i})\n  br label %next0\n");
        }

        _text.Append($"next{members.Count}:\n  ret void\n}}\n");
    }

    // A function that does something for each class behind an interface, nothing for null, and fails for any other object. It frees
    // the object, or it gets the lists of the group to which the interface leads back and adds an object of the group to the one of
    // its class. No way leads from the other classes to the group, so their objects are freed at once.
    private void EmitInterfaceFunction(int type, bool isPassOn)
    {
        string name = isPassOn ? PassOnFunction(type) : DropFunction(type);
        var info = Code.Classes[type];
        var members = isPassOn ? MembersOf(_groups.FirstAround(type)) : new List<int>();
        _runtime.Use("unexpected_class");
        _text.Append($"\ndefine internal void {name}(ptr %object{(isPassOn ? ", ptr %pending" : "")}) {{\nentry:\n");
        _text.Append("  %missing = icmp eq ptr %object, null\n  br i1 %missing, label %done, label %look\nlook:\n");
        _text.Append("  %number = load i32, ptr %object\n  switch i32 %number, label %unknown [");
        for (int i = 0; i < info.ImplementerCount; i++)
        {
            int behind = Code.Implementers[info.FirstImplementer + i];
            _text.Append($"\n    i32 {NumberOf(behind)}, label %class{behind}");
        }

        _text.Append("\n  ]\nunknown:\n  call void @safesharp_fail_unexpected_class(ptr null)\n  br label %unknown\n");
        for (int i = 0; i < info.ImplementerCount; i++)
        {
            int behind = Code.Implementers[info.FirstImplementer + i];
            int member = members.IndexOf(behind);
            _text.Append($"class{behind}:\n");
            if (member < 0)
            {
                EmitDrop(Code.TypeOfClass(TypeKind.Owner, behind), "%object", $"%unused{behind}");
            }
            else
            {
                string typeName = ClassName(behind);
                _text.Append($"  %list{member} = getelementptr ptr, ptr %pending, i32 {member}\n  %first{member} = load ptr, ptr %list{member}\n");
                _text.Append($"  %link{member} = getelementptr {typeName}, ptr %object, i32 0, i32 {LinkIndex(behind)}\n");
                _text.Append($"  store ptr %first{member}, ptr %link{member}\n  store ptr %object, ptr %list{member}\n");
            }

            _text.Append("  br label %done\n");
        }

        _text.Append("done:\n  ret void\n}\n");
    }

    // The classes of a group.
    private List<int> MembersOf(int first)
    {
        var members = new List<int>();
        for (int type = first; type >= 0; type = _groups.Next(type))
        {
            members.Add(type);
        }

        return members;
    }

    // A function for a struct that leads back to its group, with the address of the struct in its object and that of the lists of the
    // group. One function for each struct, and not its fields in each place that has it, keeps the module small.
    private void EmitPassOnFunction(int type)
    {
        string name = PassOnFunction(type);
        var members = MembersOf(_groups.FirstAround(type));
        _text.Append($"\ndefine internal void {name}(ptr %part, ptr %pending) {{\nentry:\n");
        EmitPassOn(type, "%part", "", true, in members);
        _text.Append("  ret void\n}\n");
    }

    // Adds each object of the group that a part of an object owns to its list, and releases everything else in the part. The part is
    // the object itself, or a struct in it that leads back to the group. Dropping such a struct as a whole would call the
    // function of the group again, once for each object of a chain, so it has a function that does the same with its fields. The
    // prefix makes the names of the registers unique.
    private void EmitPassOn(int type, string container, string prefix, bool isPart, in List<int> members)
    {
        string typeName = ClassName(type);
        for (int f = 0; f < Code.Classes[type].FieldCount; f++)
        {
            int field = FieldType(type, f);
            if (!Code.IsReleased(field))
            {
                continue;
            }

            string id = $"{prefix}{f}";
            var program = _program.Peek();
            bool leadsBack = _groups.LeadsBack(in program, field, members[0]);
            if (leadsBack && Code.KindOf(field) != TypeKind.Struct)
            {
                // Objects behind an interface, each of which goes to the list of its class, or an array of these or of structs.
                int part = ClassGroups.OwnedClass(in program, field);
                string hidden = EmitLoadOwner(type, container, f, id);
                int known = Code.IsNullable(field) ? Code.ElementOf(field) : field;
                if (Code.KindOf(known) == TypeKind.Array && part < 0)
                {
                    EmitPassOnElements(Code.ElementOf(known), hidden, id);
                }
                else if (Code.KindOf(known) == TypeKind.Array)
                {
                    EmitAddElements(Code.ElementOf(Code.ElementOf(known)), part, "%pending", hidden, id);
                }
                else
                {
                    string passOn = PassOnFunction(ClassOf(known));
                    _text.Append($"  call void {passOn}(ptr {hidden}, ptr %pending)\n");
                }

                continue;
            }

            if (leadsBack)
            {
                string function = PassOnFunction(ClassOf(field));
                _text.Append($"  %address{id} = getelementptr {typeName}, ptr {container}, i32 0, i32 {FieldIndex(type, f)}\n");
                _text.Append($"  call void {function}(ptr %address{id}, ptr %pending)\n");
                continue;
            }

            string owner = EmitLoadOwner(type, container, f, id);
            EmitFreeLater(field, owner, id, isPart, in members);
        }
    }

    // Frees what an owner has, or adds it to a list if it is of the group.
    private void EmitFreeLater(int field, string owner, string id, bool isPart, in List<int> members)
    {
        var program = _program.Peek();
        int part = ClassGroups.OwnedClass(in program, field);
        int member = part < 0 ? -1 : members.IndexOf(part);
        if (member < 0)
        {
            EmitDrop(field, owner, $"%elements{id}");
            return;
        }

        string list = $"%pending{member}";
        if (isPart)
        {
            list = $"%list{id}";
            _text.Append($"  {list} = getelementptr ptr, ptr %pending, i32 {member}\n");
        }

        int whole = Code.IsNullable(field) ? Code.ElementOf(field) : field;
        if (Code.KindOf(whole) == TypeKind.Array)
        {
            EmitAddElements(Code.ElementOf(Code.ElementOf(whole)), part, list, owner, id);
            return;
        }

        string typeName = ClassName(part);
        owner = EmitRelease(part, owner, $"%last{id}");
        _text.Append($"  %missing{id} = icmp eq ptr {owner}, null\n  br i1 %missing{id}, label %added{id}, label %add{id}\nadd{id}:\n");
        _text.Append($"  %first{id} = load ptr, ptr {list}\n");
        _text.Append($"  %link{id} = getelementptr {typeName}, ptr {owner}, i32 0, i32 {LinkIndex(part)}\n");
        _text.Append($"  store ptr %first{id}, ptr %link{id}\n  store ptr {owner}, ptr {list}\n  br label %added{id}\nadded{id}:\n");
    }

    // Adds the elements of an array of objects of the group to the list of objects that are still to be freed, and frees the array.
    // If the elements are arrays themselves, it does the same with each of them.
    private void EmitAddElements(int element, int type, string list, string array, string id)
    {
        bool isArray = Code.KindOf(element) == TypeKind.Array;
        string address = isArray ? $"%inner{id}" : $"%item{id}";
        string slot = TypeName(element);
        _text.Append($"  %elements{id} = extractvalue {ArrayType} {array}, 0\n  %length{id} = extractvalue {ArrayType} {array}, 1\n");
        _text.Append($"  br label %start{id}\nstart{id}:\n  br label %test{id}\ntest{id}:\n");
        _text.Append($"  %index{id} = phi i32 [ 0, %start{id} ], [ %following{id}, %step{id} ]\n");
        _text.Append($"  %more{id} = icmp slt i32 %index{id}, %length{id}\n  br i1 %more{id}, label %element{id}, label %freed{id}\nelement{id}:\n");
        _text.Append($"  %slot{id} = getelementptr {slot}, ptr %elements{id}, i32 %index{id}\n  %item{id} = load {slot}, ptr %slot{id}\n");
        if (isArray)
        {
            _text.Append($"  {address} = extractvalue {ArrayType} %item{id}, 0\n");
        }
        else
        {
            address = EmitRelease(type, address, $"%last{id}");
        }

        _text.Append($"  %missing{id} = icmp eq ptr {address}, null\n  br i1 %missing{id}, label %step{id}, label %add{id}\nadd{id}:\n");
        if (isArray)
        {
            EmitAddElements(Code.ElementOf(Code.ElementOf(element)), type, list, $"%item{id}", $"{id}.e");
        }
        else if (Code.Classes[type].IsInterface)
        {
            string passOn = PassOnFunction(type);
            _text.Append($"  call void {passOn}(ptr %item{id}, ptr {list})\n");
        }
        else
        {
            string typeName = ClassName(type);
            _text.Append($"  %first{id} = load ptr, ptr {list}\n");
            _text.Append($"  %link{id} = getelementptr {typeName}, ptr {address}, i32 0, i32 {LinkIndex(type)}\n");
            _text.Append($"  store ptr %first{id}, ptr %link{id}\n  store ptr {address}, ptr {list}\n");
        }

        string free = _runtime.Use("free");
        _text.Append($"  br label %step{id}\nstep{id}:\n  %following{id} = add i32 %index{id}, 1\n  br label %test{id}\nfreed{id}:\n");
        _text.Append($"  call void {free}(ptr %elements{id})\n");
    }

    // Passes on what is in the elements of an array of structs that lead back to the group, and frees the array. If the elements are
    // arrays themselves, it does the same with each of them. A missing array has no elements.
    private void EmitPassOnElements(int element, string array, string id)
    {
        int type = Code.IsNullable(element) ? Code.ElementOf(element) : element;
        string slot = TypeName(type);
        _text.Append($"  %elements{id} = extractvalue {ArrayType} {array}, 0\n  %length{id} = extractvalue {ArrayType} {array}, 1\n");
        _text.Append($"  br label %start{id}\nstart{id}:\n  br label %test{id}\ntest{id}:\n");
        _text.Append($"  %index{id} = phi i32 [ 0, %start{id} ], [ %following{id}, %step{id} ]\n");
        _text.Append($"  %more{id} = icmp slt i32 %index{id}, %length{id}\n  br i1 %more{id}, label %element{id}, label %freed{id}\nelement{id}:\n");
        _text.Append($"  %slot{id} = getelementptr {slot}, ptr %elements{id}, i32 %index{id}\n");
        if (Code.KindOf(type) == TypeKind.Array)
        {
            _text.Append($"  %item{id} = load {slot}, ptr %slot{id}\n");
            EmitPassOnElements(Code.ElementOf(type), $"%item{id}", $"{id}.e");
        }
        else
        {
            string function = PassOnFunction(ClassOf(type));
            _text.Append($"  call void {function}(ptr %slot{id}, ptr %pending)\n");
        }

        string free = _runtime.Use("free");
        _text.Append($"  br label %step{id}\nstep{id}:\n  %following{id} = add i32 %index{id}, 1\n  br label %test{id}\nfreed{id}:\n");
        _text.Append($"  call void {free}(ptr %elements{id})\n");
    }

    // For each type of the elements of an array that is freed somewhere: a function that frees the elements in the order of their
    // indices, and then the array.
    private void EmitArrayDropFunctions()
    {
        // Freeing an array of arrays also needs the function for the inner ones, so those come later.
        var emitted = new HashSet<int>();
        int type = FindArrayDrop(in emitted);
        while (type >= 0)
        {
            emitted.Add(type);
            string name = ArrayDropFunction(type);
            string typeName = TypeName(type);
            _text.Append($"\ndefine internal void {name}(ptr %elements, i32 %length) {{\nentry:\n  br label %test\ntest:\n");
            _text.Append("  %index = phi i32 [ 0, %entry ], [ %following, %element ]\n  %more = icmp slt i32 %index, %length\n");
            _text.Append("  br i1 %more, label %element, label %done\nelement:\n");
            _text.Append($"  %slot = getelementptr {typeName}, ptr %elements, i32 %index\n  %item = load {typeName}, ptr %slot\n");
            EmitDrop(type, "%item", "%inner");
            string free = _runtime.Use("free");
            _text.Append($"  %following = add i32 %index, 1\n  br label %test\ndone:\n  call void {free}(ptr %elements)\n  ret void\n}}\n");
            type = FindArrayDrop(in emitted);
        }
    }

    // The next type in an order that does not depend on where the arrays are freed: the deepest first.
    private int FindArrayDrop(in HashSet<int> emitted)
    {
        var program = _program.Peek();
        int found = -1;
        foreach (int type in _arrayDrops)
        {
            if (!emitted.Contains(type) && (found < 0 || ComesBefore(in program, type, found)))
            {
                found = type;
            }
        }

        return found;
    }

    private static bool ComesBefore(in Mir mir, int a, int b)
    {
        int depth = Depth(in mir, a) - Depth(in mir, b);
        if (depth != 0)
        {
            return depth > 0;
        }

        int part = ClassGroups.OwnedClass(in mir, a) - ClassGroups.OwnedClass(in mir, b);
        if (part != 0)
        {
            return part < 0;
        }

        string first = Names.OfType(in mir, a);
        string second = Names.OfType(in mir, b);
        for (int i = 0; i < first.Length && i < second.Length; i++)
        {
            if (first[i] != second[i])
            {
                return first[i] < second[i];
            }
        }

        return first.Length < second.Length;
    }

    private static int Depth(in Mir mir, int type)
    {
        int depth = 0;
        for (int element = mir.ElementOf(type); element >= 0; element = mir.ElementOf(element))
        {
            depth++;
        }

        return depth;
    }

    private string EmitLoadOwner(int type, string container, int field, string suffix)
    {
        string typeName = ClassName(type);
        string fieldName = TypeName(FieldType(type, field));
        _text.Append($"  %address{suffix} = getelementptr {typeName}, ptr {container}, i32 0, i32 {FieldIndex(type, field)}\n");
        _text.Append($"  %owner{suffix} = load {fieldName}, ptr %address{suffix}\n");
        return $"%owner{suffix}";
    }

    // Frees an owner, which can be null if its type says so, or releases a share of a string. The register is a free one.
    private void EmitDrop(int type, string owner, string register)
    {
        if (Code.IsNullable(type))
        {
            type = Code.ElementOf(type);
        }

        if (type == Text)
        {
            string release = _runtime.Use("release_text");
            _text.Append($"  call void {release}({StringType} {owner})\n");
            return;
        }

        if (Code.KindOf(type) == TypeKind.Struct)
        {
            string drop = DropFunction(ClassOf(type));
            string typeName = TypeName(type);
            _text.Append($"  call void {drop}({typeName} {owner})\n");
            return;
        }

        if (Code.KindOf(type) == TypeKind.Array)
        {
            _text.Append($"  {register} = extractvalue {ArrayType} {owner}, 0\n");
            int element = Code.ElementOf(type);
            if (Code.IsReleased(element))
            {
                // An array of objects, arrays or strings frees its elements first.
                element = Code.IsNullable(element) ? Code.ElementOf(element) : element;
                if (!_arrayDrops.Contains(element))
                {
                    _arrayDrops.Add(element);
                }

                string dropArray = ArrayDropFunction(element);
                _text.Append($"  {register}.length = extractvalue {ArrayType} {owner}, 1\n");
                _text.Append($"  call void {dropArray}(ptr {register}, i32 {register}.length)\n");
                return;
            }

            owner = register;
        }
        else if (Code.Classes[ClassOf(type)].IsInterface)
        {
            string dropHidden = DropFunction(ClassOf(type));
            _text.Append($"  call void {dropHidden}(ptr {owner})\n");
            return;
        }
        else if (OwnsMore(ClassOf(type)))
        {
            int dropped = ClassOf(type);
            int first = _groups.IsRecursive(dropped) ? _groups.First(dropped) : dropped;
            string drop = DropFunction(first);
            _text.Append($"  call void {drop}(");
            for (int member = first; member >= 0; member = _groups.Next(member))
            {
                _text.Append(member == first ? "ptr " : ", ptr ").Append(member == dropped ? owner : "null");
            }

            _text.Append(")\n");
            return;
        }

        string free = _runtime.Use("free");
        _text.Append($"  call void {free}(ptr {owner})\n"); // Does nothing for null.
    }

    private void EmitStartFunction(string name)
    {
        if (_runtime.IsUsed(name))
        {
            _text.Append($"  call void @safesharp_{name}()\n");
        }
    }

    private void EmitMain()
    {
        string entry = Symbol(Code.EntryPoint);
        bool hasStatus = Code.Methods[Code.EntryPoint].ReturnType != (int)TypeKind.Void;
        string run = _runtime.Use(_runtime.IsWindows ? "keep_stack_for_overflow" : "run_main_thread");
        if (!_runtime.IsWindows && _runtime.IsUsed("allocate") && !_runtime.HasThreads)
        {
            _runtime.Use("use_one_heap"); // With threads, each needs a heap of its own, or all would wait for one.
        }

        EmitStartOfMain();
        EmitStartFunction("keep_stack_for_overflow");
        EmitStartFunction("set_binary_mode");
        EmitStartFunction("ignore_broken_pipe");
        EmitStartFunction("use_one_heap");
        EmitStartFunction("reserve_standard");
        if (_runtime.IsWindows)
        {
            _text.Append(hasStatus ? $"  %status = call i32 {entry}()\n  ret i32 %status\n}}\n" : $"  call void {entry}()\n  ret i32 0\n}}\n");
            return;
        }

        // On Linux, the program runs on a thread with the stack of Windows.
        _text.Append($"  %status = call i32 {run}(ptr @safesharp_main_thread)\n  ret i32 %status\n}}\n");
        _text.Append("\ndefine internal ptr @safesharp_main_thread(ptr %status) {\nentry:\n");
        _text.Append(hasStatus
            ? $"  %result = call i32 {entry}()\n  store i32 %result, ptr %status\n  ret ptr null\n}}\n"
            : $"  call void {entry}()\n  store i32 0, ptr %status\n  ret ptr null\n}}\n");
    }

    private int TypeOf(int local) => Code.Locals[_method.FirstLocal + local].Type;

    private void EmitMethod()
    {
        string symbol = Symbol(_method.Id);
        string result = TypeName(_method.ReturnType);
        _text.Append($"\ndefine internal {result} {symbol}(");
        for (int i = 1; i <= _method.ParameterCount; i++)
        {
            string type = TypeName(TypeOf(i));
            _text.Append(i == 1 ? "" : ", ").Append($"{type} %arg{i}");
        }

        _text.Append(!_method.IsOfLibrary ? "" : _method.ParameterCount > 0 ? ", ptr %at" : "ptr %at");
        _text.Append(") {\nentry:\n");
        _span = -1;
        if (_method.Trusted != TrustedKind.None)
        {
            EmitTrusted();
            return;
        }

        for (int i = 0; i < _method.LocalCount; i++)
        {
            if (TypeOf(i) != (int)TypeKind.Void)
            {
                string type = StorageTypeName(TypeOf(i));
                _text.Append($"  %local{i} = alloca {type}\n");
            }
        }

        for (int i = 1; i <= _method.ParameterCount; i++)
        {
            Store(TypeOf(i), $"%local{i}", $"%arg{i}");
        }

        _text.Append("  br label %bb0\n");
        for (int i = 0; i < _method.BlockCount; i++)
        {
            _text.Append($"bb{i}:\n");
            var block = Code.Blocks[_method.FirstBlock + i];
            EmitStatements(block);
            EmitTerminator(i, block);
        }

        _text.Append("}\n");
    }

    // The verifier has compared the signatures of the method and of what it calls.
    private void EmitTrusted()
    {
        if (_method.Trusted == TrustedKind.Started)
        {
            EmitStarted();
            return;
        }

        if (_method.Trusted == TrustedKind.Parallel)
        {
            string name = Code.Strings[_method.Name];
            string start = "@" + Quote($"thread {name}");
            string run = _runtime.Use("run_threads");
            string result = _runtime.IsWindows ? "i32" : "ptr";
            string given = TypeName(TypeOf(3));
            bool isText = given != "ptr";
            if (isText)
            {
                _text.Append($"  %lent = alloca {given}\n  store {given} %arg3, ptr %lent\n");
            }

            _text.Append("  %shared = alloca { ptr, ptr }\n  %second = getelementptr { ptr, ptr }, ptr %shared, i32 0, i32 1\n");
            _text.Append($"  store ptr %arg2, ptr %shared\n  store ptr {(isText ? "%lent" : "%arg3")}, ptr %second\n");
            _text.Append($"  call void {run}(i32 %arg1, ptr {start}, ptr %shared, ptr %at)\n  ret void\n}}\n");
            _text.Append($"\ndefine internal {result} {start}(ptr %start) {{\nentry:\n");
            if (_runtime.IsWindows)
            {
                string keep = _runtime.Use("keep_stack_for_overflow");
                _text.Append($"  call void {keep}()\n");
            }

            _text.Append($"  %number_address = getelementptr {ThreadStart}, ptr %start, i32 0, i32 1\n");
            _text.Append("  %shared = load ptr, ptr %start\n  %number = load i32, ptr %number_address\n");
            _text.Append("  %second = getelementptr { ptr, ptr }, ptr %shared, i32 0, i32 1\n  %work = load ptr, ptr %shared\n  %given = load ptr, ptr %second\n");
            string ending = _runtime.IsWindows ? "0" : "null";
            _text.Append(isText ? $"  %value = load {given}, ptr %given\n" : "");
            string invoke = CallOf(_method.Target, $"ptr %work, i32 %number, {given} {(isText ? "%value" : "%given")}");
            _text.Append($"  {invoke}\n  ret {result} {ending}\n}}\n");
            return;
        }

        int type = ClassOf(Code.ElementOf(TypeOf(1)));
        string typeName = ClassName(type);
        string check = _runtime.Use("check_proven");
        string enter = _runtime.Use("enter_lock");
        int position = LockIndex(type);
        _text.Append($"  %object = load ptr, ptr %arg1\n  call void {check}(ptr %object, ptr %at)\n");
        _text.Append($"  %content = getelementptr {typeName}, ptr %object, i32 0, i32 0\n  %lock = getelementptr {typeName}, ptr %object, i32 0, i32 {position}\n");
        _text.Append($"  call void {enter}(ptr %lock, ptr %at)\n");
        if (_method.Trusted == TrustedKind.LockedWithTest)
        {
            string wait = _runtime.Use("wait_for_change");
            var tester = Code.Methods[_method.Test];
            string tested = TypeName(Code.Locals[tester.FirstLocal + 2].Type);
            bool isText = tested != "ptr";
            _text.Append("  br label %try\ntry:\n").Append(isText ? $"  %value = load {tested}, ptr %content\n" : "");
            string test = CallOf(_method.Test, $"ptr %arg2, {tested} {(isText ? "%value" : "%content")}");
            _text.Append($"  %possible = {test}\n");
            _text.Append($"  br i1 %possible, label %change, label %wait\nwait:\n  call void {wait}(ptr %lock)\n  br label %try\nchange:\n");
        }

        string leave = _runtime.Use("leave_lock");
        string change = CallOf(_method.Target, "ptr %arg2, ptr %content");
        _text.Append($"  {change}\n  call void {leave}(ptr %lock)\n  ret void\n}}\n");
    }

    private void EmitStarted()
    {
        string target = Symbol(_method.Target);
        string name = Code.Strings[_method.Name];
        string start = "@" + Quote($"thread {name}");
        string result = _runtime.IsWindows ? "i32" : "ptr";
        string worker = ClassName(ClassOf(_method.ReturnType));
        string allocate = _runtime.Use("allocate");
        string begin = _runtime.Use("start_thread");
        _text.Append($"  %worker = call ptr {allocate}(i64 ptrtoint (ptr getelementptr ({worker}, ptr null, i32 1) to i64))\n");
        _text.Append($"  %handle = call i64 {begin}(ptr {start}, ptr %arg1)\n");
        _text.Append($"  %address = getelementptr {worker}, ptr %worker, i32 0, i32 0\n  store i64 %handle, ptr %address\n  ret ptr %worker\n}}\n");
        _text.Append($"\ndefine internal {result} {start}(ptr %start) {{\nentry:\n");
        if (_runtime.IsWindows)
        {
            string keep = _runtime.Use("keep_stack_for_overflow");
            _text.Append($"  call void {keep}()\n");
        }

        string ending = _runtime.IsWindows ? "0" : "null";

        // Whoever started the thread is no longer there, so a failure outside the program's own code has no place.
        string place = Code.Methods[_method.Target].IsOfLibrary ? ", ptr null" : "";
        _text.Append($"  %object = load ptr, ptr %start\n  call void {target}(ptr %object{place})\n  ret {result} {ending}\n}}\n");
    }

    private void EmitStatements(Block block)
    {
        bool hasOutput = false;
        bool isSwitched = false;
        for (int i = 0; i < block.StatementCount; i++)
        {
            var statement = Code.Statements[block.FirstStatement + i];
            bool isWrite = statement.Kind is StatementKind.Write or StatementKind.WriteLineEnd;

            // One call of the program keeps the output until all of it is written.
            if (_runtime.HasThreads && !hasOutput && isWrite)
            {
                CallRuntime("lock_output", "");
                hasOutput = true;
            }

            if (isWrite && statement.Value.Flag && !isSwitched)
            {
                CallRuntime("switch_output", "i32 2");
                isSwitched = true;
            }

            EmitStatement(statement);
            if (isWrite && !IsBeforeLineEnd(block, i + 1, statement.Value.Flag))
            {
                CallRuntime("flush_output", "");
                if (isSwitched)
                {
                    CallRuntime("switch_output", "i32 1");
                    isSwitched = false;
                }

                if (hasOutput)
                {
                    CallRuntime("unlock_output", "");
                    hasOutput = false;
                }
            }
        }
    }

    // A line end cannot fail, and freeing a string before it neither, so it can share the system call. Anything else could, or
    // could take time.
    private bool IsBeforeLineEnd(Block block, int position, bool isError)
    {
        for (int i = position; i < block.StatementCount; i++)
        {
            var next = Code.Statements[block.FirstStatement + i];
            if (next.Kind != StatementKind.Drop || !Code.IsText(TypeOf(next.Local)))
            {
                return next.Kind == StatementKind.WriteLineEnd && next.Value.Flag == isError;
            }
        }

        return false;
    }

    private string NewRegister()
    {
        _nextRegister++;
        return $"%r{_nextRegister - 1}";
    }

    private string Compute(string instruction)
    {
        string register = NewRegister();
        _text.Append($"  {register} = {instruction}\n");
        return register;
    }

    private string ComputeRuntime(string type, string function, string arguments)
    {
        string symbol = _runtime.Use(function);
        return Compute($"call {type} {symbol}({arguments})");
    }

    private void CallRuntime(string function, string arguments)
    {
        string symbol = _runtime.Use(function);
        _text.Append($"  call void {symbol}({arguments})\n");
    }

    private int TypeOfOperand(Operand operand)
    {
        switch (operand.Kind)
        {
            case OperandKind.Copy:
                int type = TypeOf(operand.Place.Root);
                for (int i = 0; i < operand.Place.Count; i++)
                {
                    var projection = Code.Projections[operand.Place.First + i];
                    type = Project(type, projection);
                }

                return type;
            case OperandKind.Move:
                return TypeOf(operand.Place.Root);
            case OperandKind.Bool:
                return Bool;
            case OperandKind.String:
            case OperandKind.LineEnd:
                return Text;
            default:
                return operand.Type;
        }
    }

    private int Project(int type, Projection projection)
    {
        if (projection.Kind == ProjectionKind.Field)
        {
            return FieldType(ClassOf(type), projection.Id);
        }

        return projection.Kind == ProjectionKind.As ? Code.BehindInterface(projection.Id)
            : type == Text ? (int)TypeKind.Char
            : Code.ElementOf(type);
    }

    // Computes the address of a place. Checks its indexes and owners on the way, so there is no address of a part that does not
    // exist.
    private string Locate(Place place, out int type)
    {
        string address = $"%local{place.Root}";
        type = TypeOf(place.Root);
        for (int i = 0; i < place.Count; i++)
        {
            var projection = Code.Projections[place.First + i];
            int next = Project(type, projection);
            string typeName = TypeName(type);
            switch (projection.Kind)
            {
                case ProjectionKind.Referent:
                    address = IsLentText(type) || Code.IsSpan(type) ? address : Compute($"load ptr, ptr {address}");
                    break;

                case ProjectionKind.Field:
                    string container = Code.KindOf(type) is TypeKind.Owner or TypeKind.Shared ? Compute($"load ptr, ptr {address}") : address;
                    string className = ClassName(ClassOf(type));
                    address = Compute($"getelementptr {className}, ptr {container}, i32 0, i32 {FieldIndex(ClassOf(type), projection.Id)}");
                    break;

                case ProjectionKind.Index:
                    string elementType = StorageTypeName(next);
                    string array = Compute($"load {typeName}, ptr {address}");
                    string elements = Compute($"extractvalue {typeName} {array}, 0");
                    string length = Compute($"extractvalue {typeName} {array}, 1");
                    string position = Compute($"load i32, ptr %local{projection.Id}");
                    string at = At();
                    string offset = ComputeRuntime("i64", "check_index", $"i32 {length}, i32 {position}, ptr {at}");
                    address = Compute($"getelementptr {elementType}, ptr {elements}, i64 {offset}");
                    break;

                case ProjectionKind.NonNull:
                    // The owner stays where it is. Only its type changes.
                    string owner = Compute($"load {typeName}, ptr {address}");
                    RequireObject(type, owner, projection.IsAsserted);
                    break;

                case ProjectionKind.As:
                    string hidden = Compute($"load ptr, ptr {address}");
                    RequireClass(hidden, projection.Id);
                    break;
            }

            type = next;
        }

        return address;
    }

    // A reference to a place.
    private string Lend(Place place, bool isExclusive)
    {
        string address = Locate(place, out int type);
        if (isExclusive || !Code.IsText(type))
        {
            return address;
        }

        string typeName = TypeName(type);
        return Compute($"load {typeName}, ptr {address}");
    }

    // The address of the object or of the elements of an array.
    private string AddressOf(int owner, string value)
    {
        int element = Code.ElementOf(owner);
        return element >= 0 && Code.KindOf(element) is TypeKind.Array or TypeKind.String ? Compute($"extractvalue {ArrayType} {value}, 0") : value;
    }

    private void RequireObject(int type, string value, bool isAsserted)
    {
        string address = AddressOf(type, value);
        string at = At();
        CallRuntime(isAsserted ? "check_asserted" : "check_proven", $"ptr {address}, ptr {at}");
    }

    private void RequireClass(string value, int type)
    {
        string at = At();
        CallRuntime("check_class", $"ptr {value}, i32 {NumberOf(type)}, ptr {at}");
    }

    // Returns a register or constant, without its type.
    private string LoadOperand(Operand operand)
    {
        switch (operand.Kind)
        {
            case OperandKind.Copy:
                return Load(operand.Place);
            case OperandKind.Move:
                return Load(Mir.Whole(operand.Place.Root));
            case OperandKind.Integer:
                // LLVM integers have no sign; the signed number with the same bits is the shortest form.
                int unused = 64 - Code.BitsOf(operand.Type);
                return $"{operand.Value << unused >> unused}";
            case OperandKind.Floating:
                // The bits of a double, which LLVM also expects for a float.
                var digits = new StringBuilder("0x");
                for (int shift = 60; shift >= 0; shift -= 4)
                {
                    digits.Append(HexDigit((int)(operand.Value >> shift & 15)));
                }

                return digits.ToString();
            case OperandKind.Bool:
                return operand.Value != 0 ? "true" : "false";
            case OperandKind.String:
                string text = Code.Strings[(int)operand.Value];
                return StringConstant(text);
            case OperandKind.LineEnd:
                return StringConstant(_runtime.IsWindows ? "\r\n" : "\n");
            default:
                return "zeroinitializer";
        }
    }

    private string LoadOperandAt(int position)
    {
        var operand = Code.Operands[position];
        return LoadOperand(operand);
    }

    private List<string> LoadOperands(int first, int count)
    {
        var values = new List<string>();
        for (int i = 0; i < count; i++)
        {
            values.Add(LoadOperandAt(first + i));
        }

        return values;
    }

    private string Load(Place place)
    {
        string address = Locate(place, out int type);
        string typeName = StorageTypeName(type);
        string value = Compute($"load {typeName}, ptr {address}");
        return type == Bool ? Compute($"icmp ne i8 {value}, 0") : value;
    }

    private void Store(int type, string address, string value)
    {
        string stored = ToStorage(type, value);
        string typeName = StorageTypeName(type);
        _text.Append($"  store {typeName} {stored}, ptr {address}\n");
    }

    private void StoreAt(Place place, string value)
    {
        string address = Locate(place, out int type);
        Store(type, address, value);
    }

    private string ToStorage(int type, string value) => type == Bool ? Compute($"zext i1 {value} to i8") : value;

    private void EmitStatement(Statement statement)
    {
        _span = statement.Span;
        switch (statement.Kind)
        {
            case StatementKind.Assign:
                string assigned = EmitValue(statement.Value);
                StoreAt(statement.Place, assigned);
                break;

            case StatementKind.Replace:
                string value = LoadOperandAt(statement.Value.FirstOperand);
                string address = Locate(statement.Place, out int type);
                string typeName = TypeName(type);
                string previous = Compute($"load {typeName}, ptr {address}");
                Store(type, address, value);
                string free = NewRegister();
                EmitDrop(type, previous, free);
                break;

            case StatementKind.Check:
                Locate(statement.Place, out _);
                break;

            case StatementKind.Rebind:
                int reference = TypeOf(statement.Local);
                string part = Lend(statement.Place, Code.KindOf(reference) == TypeKind.ExclusiveReference);
                string referenceName = TypeName(reference);
                _text.Append($"  store {referenceName} {part}, ptr %local{statement.Local}\n");
                break;

            case StatementKind.Write:
                var values = LoadOperands(statement.Value.FirstOperand, statement.Value.OperandCount);
                for (int i = 0; i < values.Count; i++)
                {
                    var operand = Code.Operands[statement.Value.FirstOperand + i];
                    EmitWrite(TypeOfOperand(operand), values[i]);
                }

                break;

            case StatementKind.WriteLineEnd:
                string end = LoadOperand(new Operand { Kind = OperandKind.LineEnd });
                EmitWrite(Text, end);
                break;

            case StatementKind.Drop:
                EmitDropOf(statement.Local, false);
                break;

            case StatementKind.Close:
                EmitDropOf(statement.Local, true);
                break;

            case StatementKind.Split:
                EmitSplit(statement);
                break;

            case StatementKind.StorageDead:
                break; // A reference owns nothing, so the end of its loan needs no code.
        }
    }

    // The verifier ensures that the first field of what is closed is the handle, unless the program has already disposed the object. The
    // runtime does nothing for null.
    private void EmitDropOf(int local, bool isClosed)
    {
        string owner = Load(Mir.Whole(local));
        int type = TypeOf(local);
        int closed = isClosed ? ClassOf(Code.IsNullable(type) ? Code.ElementOf(type) : type) : 0;
        if (isClosed && !Code.Classes[closed].IsDisposable)
        {
            CallRuntime(Code.Classes[closed].IsThread ? "join_thread" : "close_file", $"ptr {owner}");
        }

        string free = NewRegister();
        EmitDrop(TypeOf(local), owner, free);
    }

    private string Widen(int type, string value) => EmitConversion(value, type, Code.IsSigned(type) ? Int64 : UInt64);

    private void EmitWrite(int type, string value)
    {
        if (Code.IsText(type))
        {
            CallRuntime("write_text", $"{StringType} {value}");
        }
        else if (type == Bool)
        {
            CallRuntime("write_bool", $"i1 {value}");
        }
        else if (type == (int)TypeKind.Char)
        {
            CallRuntime("write_character", $"i16 {value}");
        }
        else
        {
            string wide = Widen(type, value);
            CallRuntime(Code.IsSigned(type) ? "write_signed" : "write_unsigned", $"i64 {wide}");
        }
    }

    // Measures every piece, creates a string of the length of all, and then stores the pieces one after the other.
    private string EmitJoin(Rvalue join)
    {
        var pieces = new List<MeasuredPiece>();
        for (int i = 0; i < join.PieceCount; i++)
        {
            var piece = Code.Pieces[join.FirstPiece + i];
            pieces.Add(Measure(piece));
        }

        string total = "0";
        foreach (var piece in pieces)
        {
            string wide = Compute($"zext i32 {piece.Length} to i64");
            total = Compute($"add i64 {total}, {wide}");
        }

        string text = ComputeRuntime(StringType, "create_text", $"i64 {total}");
        string target = Compute($"extractvalue {StringType} {text}, 0");
        foreach (var piece in pieces)
        {
            switch (piece.Copy)
            {
                case PieceCopy.Characters:
                    CallRuntime("append_characters", $"ptr {target}, ptr {piece.Value}, i32 {piece.Length}");
                    break;
                case PieceCopy.Character:
                    _text.Append($"  store i16 {piece.Value}, ptr {target}\n");
                    break;
                case PieceCopy.Bool:
                    CallRuntime("append_bool", $"ptr {target}, i1 {piece.Value}");
                    break;
                case PieceCopy.Integer:
                    CallRuntime("append_integer", $"ptr {target}, i64 {piece.Value}, i1 {piece.IsNegative}, i32 {piece.Length}");
                    break;
            }

            target = Compute($"getelementptr i16, ptr {target}, i32 {piece.Length}");
        }

        return text;
    }

    private MeasuredPiece Measure(Piece piece)
    {
        if (piece.Kind != PieceKind.Value)
        {
            string source = Load(piece.Characters);
            string characters = Compute($"extractvalue {StringType} {source}, 0");
            string available = Compute($"extractvalue {StringType} {source}, 1");
            if (piece.Kind == PieceKind.Elements)
            {
                return new MeasuredPiece { Copy = PieceCopy.Characters, Length = available, Value = characters };
            }

            string start = LoadOperandAt(piece.FirstOperand);
            string length = LoadOperandAt(piece.FirstOperand + 1);
            string at = At();
            CallRuntime("check_slice", $"i32 {available}, i32 {start}, i32 {length}, ptr {at}");
            string first = Compute($"getelementptr i16, ptr {characters}, i32 {start}");
            return new MeasuredPiece { Copy = PieceCopy.Characters, Length = length, Value = first };
        }

        var operand = Code.Operands[piece.FirstOperand];
        int type = TypeOfOperand(operand);
        string value = LoadOperand(operand);
        if (Code.IsText(type)) // Null has no characters.
        {
            string count = Compute($"extractvalue {StringType} {value}, 1");
            string all = Compute($"extractvalue {StringType} {value}, 0");
            return new MeasuredPiece { Copy = PieceCopy.Characters, Length = count, Value = all };
        }

        if (type == (int)TypeKind.Char)
        {
            return new MeasuredPiece { Copy = PieceCopy.Character, Length = "1", Value = value };
        }

        if (type == Bool)
        {
            string letters = Compute($"select i1 {value}, i32 4, i32 5");
            return new MeasuredPiece { Copy = PieceCopy.Bool, Length = letters, Value = value };
        }

        // The magnitude of the smallest number is right as an unsigned one.
        string wide = Widen(type, value);
        string isNegative = "false";
        string magnitude = wide;
        if (Code.IsSigned(type))
        {
            isNegative = Compute($"icmp slt i64 {wide}, 0");
            string negated = Compute($"sub i64 0, {wide}");
            magnitude = Compute($"select i1 {isNegative}, i64 {negated}, i64 {wide}");
        }

        string digits = ComputeRuntime("i32", "measure_integer", $"i64 {magnitude}, i1 {isNegative}");
        return new MeasuredPiece { Copy = PieceCopy.Integer, Length = digits, Value = magnitude, IsNegative = isNegative };
    }

    // The address and number of the elements of a range, after a check that they exist. No address leaves the memory of the
    // elements, except the one right after them, which a range without elements can have.
    private string EmitRange(Rvalue range)
    {
        string whole = Load(range.Place);
        if (range.Code == 0)
        {
            return whole;
        }

        string available = Compute($"extractvalue {ArrayType} {whole}, 1");
        bool hasStart = range.Code % 2 == 1;
        string first = hasStart ? LoadOperandAt(range.FirstOperand) : "0";
        string count = range.Code >= 2 ? LoadOperandAt(range.FirstOperand + (hasStart ? 1 : 0)) : Compute($"sub i32 {available}, {first}");
        string at = At();
        CallRuntime("check_slice", $"i32 {available}, i32 {first}, i32 {count}, ptr {at}");
        return Range(range.Place, whole, first, count);
    }

    private string Range(Place source, string whole, string first, string count)
    {
        string elements = Compute($"extractvalue {ArrayType} {whole}, 0");
        int type = Project(TypeOfOperand(new Operand { Kind = OperandKind.Copy, Place = source }), new Projection { Kind = ProjectionKind.Index });
        string typeName = StorageTypeName(type);
        string address = Compute($"getelementptr {typeName}, ptr {elements}, i32 {first}");
        string range = Compute($"insertvalue {ArrayType} zeroinitializer, ptr {address}, 0");
        return Compute($"insertvalue {ArrayType} {range}, i32 {count}, 1");
    }

    private void EmitSplit(Statement split)
    {
        string whole = Load(split.Place);
        string position = LoadOperandAt(split.Value.FirstOperand);
        string available = Compute($"extractvalue {ArrayType} {whole}, 1");
        string rest = Compute($"sub i32 {available}, {position}");
        string at = At();
        CallRuntime("check_slice", $"i32 {available}, i32 {position}, i32 {rest}, ptr {at}");
        string first = Range(split.Place, whole, "0", position);
        StoreAt(Mir.Whole(split.Local), first);
        string second = Range(split.Place, whole, position, rest);
        StoreAt(Mir.Whole(split.Value.Code), second);
    }

    private string EmitConstants(Rvalue constant)
    {
        if (constant.OperandCount == 0)
        {
            return "zeroinitializer";
        }

        string typeName = StorageTypeName(constant.Type);
        var elements = new StringBuilder($"[{constant.OperandCount} x {typeName}] [");
        for (int i = 0; i < constant.OperandCount; i++)
        {
            var element = Code.Operands[constant.FirstOperand + i];
            string value = element.Kind == OperandKind.Bool ? $"{element.Value}" : LoadOperand(element);
            elements.Append(i == 0 ? "" : ", ").Append($"{typeName} {value}");
        }

        string all = elements.Append("]").ToString();
        return ConstantElements(all, constant.OperandCount);
    }

    private string EmitValue(Rvalue value)
    {
        int first = value.FirstOperand;
        switch (value.Kind)
        {
            case RvalueKind.Use:
                return LoadOperandAt(first);

            case RvalueKind.Share:
                string shared = Locate(value.Place, out int sharedType);
                string sharedName = TypeName(sharedType);
                string text = Compute($"load {sharedName}, ptr {shared}");
                EmitShare(sharedType, text);
                return text;

            case RvalueKind.Join:
                return EmitJoin(value);

            case RvalueKind.Repeat:
                string character = LoadOperandAt(first);
                string count = LoadOperandAt(first + 1);
                string repeatAt = At();
                return ComputeRuntime(StringType, "repeat_character", $"i16 {character}, i32 {count}, ptr {repeatAt}");

            case RvalueKind.Construct:
                return EmitConstruct(value);

            case RvalueKind.AllocateArray:
                string requested = LoadOperandAt(first);
                string elementSize = SizeOf(value.Type);
                string arrayAt = At();
                if (value.Type == Text)
                {
                    string empty = StringConstant("");
                    return ComputeRuntime(ArrayType, "allocate_texts", $"i32 {requested}, i64 {elementSize}, {StringType} {empty}, ptr {arrayAt}");
                }

                return ComputeRuntime(ArrayType, "allocate_array", $"i32 {requested}, i64 {elementSize}, ptr {arrayAt}");

            case RvalueKind.NewArray:
                return EmitNewArray(value);

            case RvalueKind.LengthOf:
                string measured = Load(value.Place);
                return Compute($"extractvalue {ArrayType} {measured}, 1");

            case RvalueKind.Borrow:
                return Lend(value.Place, value.Flag);

            case RvalueKind.BorrowRange:
                return EmitRange(value);

            case RvalueKind.ConstSlice:
                return EmitConstants(value);

            case RvalueKind.Hold:
                return Locate(value.Place, out _);

            case RvalueKind.LendNull:
                if (!value.Flag && Code.IsText(value.Type))
                {
                    return "zeroinitializer";
                }

                _lendsNull = true;
                return "@lent.null";

            case RvalueKind.Take:
                string source = Locate(value.Place, out int takenType);
                string takenName = TypeName(takenType);
                string taken = Compute($"load {takenName}, ptr {source}");
                _text.Append($"  store {takenName} zeroinitializer, ptr {source}\n");
                return taken;

            case RvalueKind.IsNull:
                string tested = Locate(value.Place, out int testedType);
                string testedName = TypeName(testedType);
                string owner = Compute($"load {testedName}, ptr {tested}");
                string address = AddressOf(testedType, owner);
                return Compute($"icmp eq ptr {address}, null");

            case RvalueKind.IsClass:
                string looked = Load(value.Place);
                return ComputeRuntime("i1", "is_class", $"ptr {looked}, i32 {NumberOf(value.Code)}");

            case RvalueKind.Downcast:
                string known = Load(Mir.Whole(value.Place.Root));
                RequireClass(known, value.Code);
                return known;

            case RvalueKind.Upcast:
            case RvalueKind.Wrap:
                return Load(Mir.Whole(value.Place.Root));

            case RvalueKind.Unwrap:
                string unwrapped = Load(Mir.Whole(value.Place.Root));
                RequireObject(TypeOf(value.Place.Root), unwrapped, false);
                return unwrapped;

            case RvalueKind.Convert:
                var converted = Code.Operands[first];
                string operand = LoadOperand(converted);
                if (value.Flag)
                {
                    EmitCheckOfConversion(operand, TypeOfOperand(converted), value.Type);
                }

                return EmitConversion(operand, TypeOfOperand(converted), value.Type);

            case RvalueKind.SystemCall:
                return EmitSystemCall(value);

            case RvalueKind.OpenFile:
                string path = Load(value.Place);
                return ComputeRuntime("i64", "open_file", $"{ArrayType} {path}, i1 {(value.Flag ? "true" : "false")}");

            case RvalueKind.Transfer:
                // The runtime compares the part of the array with its length before the system gets its address.
                string handle = LoadOperandAt(first);
                string buffer = Load(value.Place);
                string start = LoadOperandAt(first + 1);
                string size = LoadOperandAt(first + 2);
                string transferAt = At();
                return ComputeRuntime("i32", value.Flag ? "write_file" : "read_file", $"i64 {handle}, {ArrayType} {buffer}, i32 {start}, i32 {size}, ptr {transferAt}");

            case RvalueKind.RandomSeed:
                return ComputeRuntime("i64", "random_seed", "");

            case RvalueKind.ReadInput:
                return ComputeRuntime("i32", value.Flag ? "peek_input" : "read_input", "");

            case RvalueKind.Unary:
                return EmitUnary(value);

            default:
                return EmitBinary(value);
        }
    }

    private string EmitSystemCall(Rvalue call)
    {
        var function = (SystemFunction)call.Code;
        if (function is SystemFunction.LockInput or SystemFunction.UnlockInput)
        {
            if (_runtime.HasThreads)
            {
                CallRuntime(function == SystemFunction.LockInput ? "lock_input" : "unlock_input", "");
            }

            return "0";
        }

        var arguments = new StringBuilder();
        for (int i = 0; i < call.OperandCount; i++)
        {
            var argument = Code.Operands[call.FirstOperand + i];
            string value = LoadOperand(argument);
            string type = TypeName(TypeOfOperand(argument));
            arguments.Append(i == 0 ? "" : ", ").Append($"{type} {value}");
        }

        string name = function switch
        {
            SystemFunction.Listen => "listen",
            SystemFunction.LocalPort => "local_port",
            SystemFunction.Accept => "accept",
            SystemFunction.ArgumentCount => "argument_count",
            SystemFunction.ArgumentUnit => "argument_unit",
            SystemFunction.VariableUnit => "variable_unit",
            SystemFunction.AreUnitsEqual => "are_units_equal",
            SystemFunction.Exit => "exit",
            SystemFunction.TickCount => "tick_count",
            SystemFunction.Timestamp => "timestamp",
            SystemFunction.TimestampFrequency => "timestamp_frequency",
            SystemFunction.ProcessorCount => "processor_count",
            SystemFunction.Connect => "connect",
            _ => "finish_writing",
        };
        return ComputeRuntime("i64", name, arguments.ToString());
    }

    private string EmitNewArray(Rvalue array)
    {
        string type = StorageTypeName(array.Type);
        var values = new List<string>();
        for (int i = 0; i < array.OperandCount; i++)
        {
            string value = LoadOperandAt(array.FirstOperand + i);
            values.Add(ToStorage(array.Type, value));
        }

        string size = SizeOf(array.Type);
        string at = At();
        string created = ComputeRuntime(ArrayType, "allocate_array", $"i32 {values.Count}, i64 {size}, ptr {at}");
        string elements = Compute($"extractvalue {ArrayType} {created}, 0");
        for (int i = 0; i < values.Count; i++)
        {
            string slot = Compute($"getelementptr {type}, ptr {elements}, i64 {i}");
            _text.Append($"  store {type} {values[i]}, ptr {slot}\n");
        }

        return created;
    }

    private string EmitConstruct(Rvalue construct)
    {
        int type = construct.Code;
        bool isStruct = Code.Classes[type].IsStruct;
        string typeName = ClassName(type);
        var values = LoadOperands(construct.FirstOperand, construct.OperandCount);
        string result = isStruct ? "zeroinitializer" : ComputeRuntime("ptr", "allocate", $"i64 ptrtoint (ptr getelementptr ({typeName}, ptr null, i32 1) to i64)");
        if (_numbered.Contains(type))
        {
            _text.Append($"  store i32 {NumberOf(type)}, ptr {result}\n");
        }

        for (int i = 0; i < values.Count; i++)
        {
            int field = FieldType(type, i);
            if (isStruct)
            {
                string stored = ToStorage(field, values[i]);
                string fieldName = StorageTypeName(field);
                result = Compute($"insertvalue {typeName} {result}, {fieldName} {stored}, {i}");
            }
            else
            {
                string address = Compute($"getelementptr {typeName}, ptr {result}, i32 0, i32 {FieldIndex(type, i)}");
                Store(field, address, values[i]);
            }
        }

        if (Code.Classes[type].IsShared)
        {
            string count = Compute($"getelementptr {typeName}, ptr {result}, i32 0, i32 {LockIndex(type)}");
            _text.Append($"  store i64 1, ptr {count}\n");
        }

        return result;
    }

    private string EmitConversion(string value, int from, int to)
    {
        string fromName = TypeName(from);
        string toName = TypeName(to);
        if (Code.IsFloating(from) && Code.IsInteger(to))
        {
            // Out of range, the plain instructions return poison.
            string sign = Code.IsSigned(to) ? "s" : "u";
            string suffix = from == (int)TypeKind.Single ? "f32" : "f64";
            return Compute($"call {toName} @llvm.fpto{sign}i.sat.{toName}.{suffix}({fromName} {value})");
        }

        string instruction;
        if (!Code.IsInteger(from))
        {
            if (from == to)
            {
                return value;
            }

            instruction = to == (int)TypeKind.Double ? "fpext" : "fptrunc";
        }
        else if (!Code.IsInteger(to))
        {
            instruction = Code.IsSigned(from) ? "sitofp" : "uitofp";
        }
        else if (Code.BitsOf(from) == Code.BitsOf(to))
        {
            return value;
        }
        else
        {
            instruction = Code.BitsOf(from) > Code.BitsOf(to) ? "trunc" : Code.IsSigned(from) ? "sext" : "zext";
        }

        return Compute($"{instruction} {fromName} {value} to {toName}");
    }

    // Ends the program if the number, without its fraction, is not one of the type, or is not a number.
    private void EmitCheckOfConversion(string value, int from, int to)
    {
        string name = TypeName(from);
        bool isSigned = Code.IsSigned(to);
        int bits = Code.BitsOf(to);
        if (Code.IsFloating(from))
        {
            string wide = Code.KindOf(from) == TypeKind.Double ? value : Compute($"fpext float {value} to double");
            string least = !isSigned ? "-1.0" : bits switch
            {
                8 => "-129.0",
                16 => "-32769.0",
                32 => "-2147483649.0",
                _ => "-9223372036854775808.0",
            };
            string end = bits switch
            {
                8 => isSigned ? "128.0" : "256.0",
                16 => isSigned ? "32768.0" : "65536.0",
                32 => isSigned ? "2147483648.0" : "4294967296.0",
                _ => isSigned ? "9223372036854775808.0" : "18446744073709551616.0",
            };
            string above = Compute($"fcmp {(isSigned && bits == 64 ? "oge" : "ogt")} double {wide}, {least}");
            string below = Compute($"fcmp olt double {wide}, {end}");
            string fits = Compute($"and i1 {above}, {below}");
            string fails = Compute($"xor i1 {fits}, true");
            CheckOverflow(fails);
            return;
        }

        bool wasSigned = Code.IsSigned(from);
        int fromBits = Code.BitsOf(from);
        if (wasSigned && (!isSigned || bits < fromBits))
        {
            long minimum = isSigned ? long.MinValue >> (64 - bits) : 0;
            string isBelow = Compute($"icmp slt {name} {value}, {minimum}");
            CheckOverflow(isBelow);
        }

        int valueBits = bits - (isSigned ? 1 : 0);
        if (valueBits < fromBits - (wasSigned ? 1 : 0))
        {
            long maximum = (1L << valueBits) - 1;
            string isAbove = Compute($"icmp {(wasSigned ? "sgt" : "ugt")} {name} {value}, {maximum}");
            CheckOverflow(isAbove);
        }
    }

    private void CheckOverflow(string condition)
    {
        string at = At();
        CallRuntime("check_overflow", $"i1 {condition}, ptr {at}");
    }

    // An operation of LLVM that gives the result and whether it does not fit.
    private string EmitChecked(string operation, int type, string left, string right)
    {
        string name = TypeName(type);
        string pair = Compute($"call {{ {name}, i1 }} @llvm.{(Code.IsSigned(type) ? "s" : "u")}{operation}.with.overflow.{name}({name} {left}, {name} {right})");
        string overflows = Compute($"extractvalue {{ {name}, i1 }} {pair}, 1");
        CheckOverflow(overflows);
        return Compute($"extractvalue {{ {name}, i1 }} {pair}, 0");
    }

    private string EmitUnary(Rvalue unary)
    {
        var operand = Code.Operands[unary.FirstOperand];
        int type = TypeOfOperand(operand);
        string value = LoadOperand(operand);
        string name = TypeName(type);
        switch ((UnaryOperator)unary.Code)
        {
            case UnaryOperator.Negate:
                return Compute(Code.IsFloating(type) ? $"fneg {name} {value}" : $"sub {name} 0, {value}");
            case UnaryOperator.NegateChecked:
                return EmitChecked("sub", type, "0", value);
            case UnaryOperator.Not:
                return Compute($"xor i1 {value}, true");
            case UnaryOperator.Complement:
                return Compute($"xor {name} {value}, -1");
            default:
                return Compute($"call double @llvm.sqrt.f64(double {value})");
        }
    }

    private string EmitBinary(Rvalue binary)
    {
        var operand = Code.Operands[binary.FirstOperand];
        int type = TypeOfOperand(operand);
        string left = LoadOperand(operand);
        string right = LoadOperandAt(binary.FirstOperand + 1);
        var kind = (BinaryOperator)binary.Code;
        string name = TypeName(type);
        if (Code.IsText(type))
        {
            string equal = ComputeRuntime("i1", "are_equal", $"{name} {left}, {name} {right}");
            return kind == BinaryOperator.Equal ? equal : Compute($"xor i1 {equal}, true");
        }

        if (Code.IsSharedObject(type))
        {
            return Compute($"icmp {(kind == BinaryOperator.Equal ? "eq" : "ne")} ptr {left}, {right}");
        }

        bool isSigned = Code.IsSigned(type);
        int bits = Code.BitsOf(type);
        if (Code.IsFloating(type))
        {
            string floating = FloatingInstruction(kind);
            return Compute($"{floating} {name} {left}, {right}");
        }

        if (kind is BinaryOperator.AddChecked or BinaryOperator.SubtractChecked or BinaryOperator.MultiplyChecked)
        {
            return EmitChecked(kind == BinaryOperator.AddChecked ? "add" : kind == BinaryOperator.SubtractChecked ? "sub" : "mul", type, left, right);
        }

        if (kind is BinaryOperator.Divide or BinaryOperator.Remainder)
        {
            string at = At();
            if (isSigned)
            {
                CallRuntime(bits == 32 ? "check_division_32" : "check_division_64", $"{name} {left}, {name} {right}, ptr {at}");
            }
            else
            {
                string isZero = Compute($"icmp eq {name} {right}, 0");
                CallRuntime("check_divisor", $"i1 {isZero}, ptr {at}");
            }
        }
        else if (kind is BinaryOperator.ShiftLeft or BinaryOperator.ShiftRight or BinaryOperator.UnsignedShiftRight)
        {
            // A larger count would give poison; C# only uses its lowest bits.
            string shift = Compute($"and i32 {right}, {bits - 1}");
            right = EmitConversion(shift, UInt32, bits == 64 ? UInt64 : UInt32);
        }

        string instruction = IntegerInstruction(kind, isSigned);
        return Compute($"{instruction} {name} {left}, {right}");
    }

    // Every comparison with NaN is false, except for "not equal".
    private static string FloatingInstruction(BinaryOperator kind) => kind switch
    {
        BinaryOperator.Add => "fadd",
        BinaryOperator.Subtract => "fsub",
        BinaryOperator.Multiply => "fmul",
        BinaryOperator.Divide => "fdiv",
        BinaryOperator.Remainder => "frem",
        BinaryOperator.Equal => "fcmp oeq",
        BinaryOperator.NotEqual => "fcmp une",
        BinaryOperator.LessThan => "fcmp olt",
        BinaryOperator.LessThanOrEqual => "fcmp ole",
        BinaryOperator.GreaterThan => "fcmp ogt",
        _ => "fcmp oge",
    };

    // Also for bool, of which only the operators without a sign are possible.
    private static string IntegerInstruction(BinaryOperator kind, bool isSigned) => kind switch
    {
        BinaryOperator.Add => "add",
        BinaryOperator.Subtract => "sub",
        BinaryOperator.Multiply => "mul",
        BinaryOperator.Divide => isSigned ? "sdiv" : "udiv",
        BinaryOperator.Remainder => isSigned ? "srem" : "urem",
        BinaryOperator.And => "and",
        BinaryOperator.Or => "or",
        BinaryOperator.Xor => "xor",
        BinaryOperator.ShiftLeft => "shl",
        BinaryOperator.ShiftRight => isSigned ? "ashr" : "lshr",
        BinaryOperator.UnsignedShiftRight => "lshr",
        BinaryOperator.Equal => "icmp eq",
        BinaryOperator.NotEqual => "icmp ne",
        BinaryOperator.LessThan => isSigned ? "icmp slt" : "icmp ult",
        BinaryOperator.LessThanOrEqual => isSigned ? "icmp sle" : "icmp ule",
        BinaryOperator.GreaterThan => isSigned ? "icmp sgt" : "icmp ugt",
        _ => isSigned ? "icmp sge" : "icmp uge",
    };

    private void EmitTerminator(int index, Block block)
    {
        _span = block.Span;
        switch (block.Kind)
        {
            case TerminatorKind.Goto:
                _text.Append($"  br label %bb{block.Next}\n");
                break;

            case TerminatorKind.CondBranch:
                string condition = LoadOperandAt(block.FirstOperand);
                _text.Append($"  br i1 {condition}, label %bb{block.Next}, label %bb{block.Otherwise}\n");
                break;

            case TerminatorKind.Call:
                EmitCall(block);
                break;

            case TerminatorKind.Fail:
                // As in the runtime, the loop does not assume that the function never returns.
                string failure = _runtime.UseFailure(block.Failure);
                string at = At();
                _text.Append($"  call void {failure}(ptr {at})\n  br label %bb{index}\n");
                break;

            case TerminatorKind.Return:
                if (_method.ReturnType == (int)TypeKind.Void)
                {
                    _text.Append("  ret void\n");
                    break;
                }

                string result = Load(Mir.Whole(0));
                string type = TypeName(_method.ReturnType);
                _text.Append($"  ret {type} {result}\n");
                break;
        }
    }

    private void EmitCall(Block call)
    {
        var arguments = new StringBuilder();
        for (int i = 0; i < call.OperandCount; i++)
        {
            var argument = Code.Operands[call.FirstOperand + i];
            string type = TypeName(TypeOfOperand(argument));
            string value = LoadOperand(argument);
            arguments.Append(i == 0 ? "" : ", ").Append($"{type} {value}");
        }

        string invoke = CallOf(call.Callee, arguments.ToString());
        if (call.HasDestination)
        {
            string returned = Compute(invoke);
            StoreAt(call.Destination, returned);
        }
        else
        {
            _text.Append($"  {invoke}\n");
        }

        _text.Append($"  br label %bb{call.Next}\n");
    }
}

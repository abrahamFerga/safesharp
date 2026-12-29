using System.Collections.Immutable;
using System.Globalization;
using System.Text;
using SafeSharp.IR;

namespace SafeSharp.Backend.LLVM;

/// <summary>
/// Emits textual LLVM IR. Integer arithmetic is emitted without nsw/nuw because C# wraps by default, floating-point
/// arithmetic without fast-math flags, and no pointer attributes are emitted: none has been justified yet. The only
/// function attribute is the stack probe of Linux modules (ADR-0015). In particular, mustprogress must never be added,
/// because C# permits side-effect-free infinite loops.
/// </summary>
public static class LlvmEmitter
{
    /// <summary>The exit status of a program that ends with a failure, see ADR-0007.</summary>
    public const int FailureStatus = 134;

    /// <summary>
    /// Makes a function allocate its frame one page at a time and write each page, so that a large frame cannot jump over
    /// the guard area below the stack. It restricts code generation and promises LLVM nothing about the program.
    /// </summary>
    private const string StackProbes = "attributes #0 = { \"probe-stack\"=\"inline-asm\" }";

    /// <summary>The same MIR gives the same module for every target, except for the details that ADR-0015 lists.</summary>
    public static string Emit(VerifiedMirProgram verified, string sourceFileName, NativeTarget target)
    {
        var program = verified.Program;
        var module = new Module(program, target);
        module.EmitDropFunctions();

        foreach (var method in program.Methods)
        {
            new MethodEmitter(module, method).Emit();
        }

        module.EmitMain();
        module.EmitArrayDropFunctions();

        var text = new StringBuilder();
        text.Append($"source_filename = {Quote(sourceFileName)}\n");
        text.Append($"target datalayout = \"{target.DataLayout}\"\n");
        text.Append($"target triple = \"{target.Triple}\"\n");
        if (program.Classes.Length > 0)
        {
            text.Append('\n');
            foreach (var type in program.Classes)
            {
                text.Append($"{ClassName(type)} = type {{ {string.Join(", ", module.FieldTypeNames(type))} }}\n");
            }
        }

        module.Runtime.Emit(text);
        module.EmitStrings(text);
        module.EmitPlaces(text);
        text.Append(module.Functions);
        return target == NativeTarget.LinuxX64 ? WithStackProbes(text.ToString()) : text.ToString();
    }

    /// <summary>
    /// Gives every function of the module the stack probes, also those of the runtime. Windows probes large frames through
    /// __chkstk by default; Linux does not. Every definition starts a line and ends it with its opening brace, which only "noinline" can precede.
    /// </summary>
    private static string WithStackProbes(string module)
    {
        string[] lines = module.Split('\n');
        for (int i = 0; i < lines.Length; i++)
        {
            if (lines[i].StartsWith("define ", StringComparison.Ordinal))
            {
                lines[i] = lines[i].EndsWith(") {", StringComparison.Ordinal) || lines[i].EndsWith(") noinline {", StringComparison.Ordinal)
                    ? $"{lines[i][..^2]} #0 {{"
                    : throw new InvalidOperationException($"Unexpected function definition '{lines[i]}'.");
            }
        }

        return $"{string.Join('\n', lines)}\n{StackProbes}\n";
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
    private sealed class Module(MirProgram program, NativeTarget target)
    {
        private readonly Dictionary<string, int> _strings = new(StringComparer.Ordinal);
        private readonly List<string> _stringsInOrder = [];
        private readonly Dictionary<string, int> _constantElements = new(StringComparer.Ordinal);
        private readonly ClassGroups _groups = new(program);
        private readonly SharedValues _shares = new(program.Classes);

        /// <summary>The places that failures name, see <see cref="Place"/>.</summary>
        private readonly Dictionary<string, int> _places = new(StringComparer.Ordinal);
        private readonly List<string> _placesInOrder = [];

        /// <summary>The types of the objects and arrays that are elements of an array that is freed somewhere.</summary>
        private readonly HashSet<MirType> _arrayDrops = [];

        public MirProgram Program => program;

        public NativeTarget Target => target;

        public LlvmRuntime Runtime { get; } = new(target, hasThreads: program.Methods.Any(m => m.Trusted is MirParallelCall or MirStartedCall));

        /// <summary>The classes whose objects can be behind an interface. These start with the number of their class, see ADR-0051.</summary>
        private readonly HashSet<ClassId> _numbered = [.. program.Classes.SelectMany(c => c.Implementers ?? [])];

        public bool HasNumber(MirClass type) => _numbered.Contains(type.Id);

        /// <summary>The number of a class in its objects. Never zero, as memory is where nothing was stored.</summary>
        public static int NumberOf(ClassId type) => type.Index + 1;

        /// <summary>The position of a field in the memory of an object or struct.</summary>
        public int FieldIndex(MirClass type, int field) => field + (HasNumber(type) ? 1 : 0);

        /// <summary>The position of what links the objects of a recursive class, after its fields.</summary>
        private int LinkIndex(MirClass type) => FieldIndex(type, type.Fields.Length);

        /// <summary>The position of what the lock of an object needs, or of the number of its shares, after its fields.</summary>
        public int LockIndex(MirClass type) => LinkIndex(type) + (_groups.IsRecursive(type) ? 1 : 0);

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
            MirTypeKind.Array or MirTypeKind.Slice => LlvmRuntime.ArrayType,
            MirTypeKind.Nullable => TypeName(type.Element!), // Null is an address of zero.
            MirTypeKind.Struct => ClassName(ClassOf(type)),
            MirTypeKind.SharedReference when IsLentText(type) => LlvmRuntime.StringType,
            MirTypeKind.SharedReference or MirTypeKind.ExclusiveReference when type.IsSpan => LlvmRuntime.ArrayType,
            MirTypeKind.Owner or MirTypeKind.Shared or MirTypeKind.SharedReference or MirTypeKind.ExclusiveReference or MirTypeKind.Hold => "ptr",
            _ when type.IsInteger => $"i{type.Bits}",
            _ => throw new InvalidOperationException($"Unknown type {type}."),
        };

        /// <summary>
        /// The type of a value in memory and in a struct. A bool occupies a whole byte that is 0 or 1, so that a
        /// reference can refer to any of them.
        /// </summary>
        public string StorageTypeName(MirType type) => type == MirType.Bool ? "i8" : TypeName(type);

        /// <summary>
        /// Whether this is a shared reference to a string. It is the string itself without a share, and not the address of a variable,
        /// because nothing can assign the variable during the loan, see ADR-0042.
        /// </summary>
        public static bool IsLentText(MirType type) => type.Kind == MirTypeKind.SharedReference && type.Element!.IsText;

        public IEnumerable<string> FieldTypeNames(MirClass type)
        {
            var fields = type.Fields.Select(f => StorageTypeName(f.Type));
            if (HasNumber(type))
            {
                fields = fields.Prepend("i32");
            }

            if (_groups.IsRecursive(type))
            {
                // Links the objects that a drop function still has to free. Otherwise zero, as every new object is.
                fields = fields.Append("ptr");
            }

            if (type.IsLock)
            {
                fields = fields.Append(LlvmRuntime.LockType(target));
            }

            if (type.IsShared)
            {
                fields = fields.Append("i64"); // The number of shares.
            }

            return type.Fields.IsEmpty && !HasNumber(type) ? ["i8"] : fields; // Objects without fields still need an allocation of their own.
        }

        /// <summary>The address of element 1 of an array at null is the size, including padding.</summary>
        public string SizeOf(MirType type)
        {
            string name = type.Kind is MirTypeKind.Owner or MirTypeKind.Shared ? ClassName(ClassOf(type)) : StorageTypeName(type);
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

            return $"{{ ptr getelementptr ({LlvmRuntime.TextBlock(value.Length)}, ptr @text.{id}, i32 0, i32 1), i32 {value.Length} }}";
        }

        /// <summary>The slice with these elements, which nothing can change.</summary>
        /// <param name="elements">An LLVM constant with its type.</param>
        public string ConstantElements(string elements, int length)
        {
            if (!_constantElements.TryGetValue(elements, out int id))
            {
                id = _constantElements.Count;
                _constantElements.Add(elements, id);
            }

            return $"{{ ptr @elements.{id}, i32 {length} }}";
        }

        /// <summary>The address of a place in the program as the runtime expects it, or null if messages cannot name it.</summary>
        public string Place(SourceSpan? span)
        {
            string place = MirSourceFile.Place(program.Files, span);
            if (place.Length == 0)
            {
                return "null";
            }

            if (!_places.TryGetValue(place, out int index))
            {
                index = _placesInOrder.Count;
                _placesInOrder.Add(place);
                _places.Add(place, index);
            }

            return $"@place.{index}";
        }

        public void EmitPlaces(StringBuilder text)
        {
            for (int i = 0; i < _placesInOrder.Count; i++)
            {
                int length = Encoding.UTF8.GetByteCount(_placesInOrder[i]);
                text.Append(i == 0 ? "\n" : "").Append(CultureInfo.InvariantCulture, $"@place.{i} = private constant {LlvmRuntime.PlaceBlock(length)} {{ i32 {length}, [{length} x i8] c{Quote(_placesInOrder[i])} }}\n");
            }
        }

        public void EmitStrings(StringBuilder text)
        {
            for (int i = 0; i < _stringsInOrder.Count; i++)
            {
                string characters = string.Join(", ", _stringsInOrder[i].Select(c => $"i16 {(int)c}"));
                text.Append(i == 0 ? "\n" : "").Append($"@text.{i} = private constant {LlvmRuntime.TextBlock(_stringsInOrder[i].Length)} {{ i64 0, [{_stringsInOrder[i].Length} x i16] [{characters}] }}\n");
            }

            foreach (var (elements, id) in _constantElements.OrderBy(e => e.Value))
            {
                text.Append(id == 0 ? "\n" : "").Append($"@elements.{id} = private constant {elements}\n");
            }

            if (LendsNull)
            {
                text.Append($"\n{NullOwner} = private constant {LlvmRuntime.ArrayType} zeroinitializer\n");
            }
        }

        /// <summary>
        /// The place that a lent reference to null refers to. Its zeros are null for every owner that can be null, and the
        /// verifier ensures that nothing stores anything there.
        /// </summary>
        public const string NullOwner = "@lent.null";

        public bool LendsNull { get; set; }

        /// <summary>
        /// Functions that free an object and everything that it owns, if there is an object. Classes without owners and
        /// strings only need free.
        /// </summary>
        public void EmitDropFunctions()
        {
            foreach (var type in program.Classes)
            {
                if (type.IsInterface)
                {
                    EmitInterfaceDropFunction(type);
                    if (_groups.GroupAround(type) is { } behind)
                    {
                        EmitInterfacePassOnFunction(type, behind);
                    }

                    continue;
                }

                if (type.IsStruct)
                {
                    var value = MirType.Struct(type.Id);
                    if (_shares.IsShared(value))
                    {
                        EmitStructFunction(type, ShareFunction(type), (field, part, _) => EmitShare(field, part));
                    }

                    if (_shares.IsReleased(value))
                    {
                        EmitStructFunction(type, DropFunction(type), EmitDrop);
                    }

                    if (_groups.GroupAround(type) is { } around)
                    {
                        EmitPassOnFunction(type, around);
                    }

                    continue;
                }

                if (!_groups.IsRecursive(type))
                {
                    EmitDropFunction(type);
                }
                else if (_groups.GroupOf(type) is var group && group[0] == type)
                {
                    EmitDropFunction(group);
                }
            }
        }

        /// <summary>A function that shares every string of a struct, or releases everything in it that must be released.</summary>
        /// <param name="emit">For a field, a value and a free register name.</param>
        private void EmitStructFunction(MirClass type, string name, Action<MirType, string, string> emit)
        {
            Functions.Append($"\ndefine internal void {name}({ClassName(type)} %value) {{\nentry:\n");
            for (int i = 0; i < type.Fields.Length; i++)
            {
                if (_shares.IsReleased(type.Fields[i].Type))
                {
                    Functions.Append($"  %field{i} = extractvalue {ClassName(type)} %value, {i}\n");
                    emit(type.Fields[i].Type, $"%field{i}", $"%elements{i}");
                }
            }

            Functions.Append("  ret void\n}\n");
        }

        /// <summary>Counts another share of a string or shared object, or of each of them in a struct.</summary>
        public void EmitShare(MirType type, string value)
        {
            if (!_shares.IsShared(type))
            {
                throw new InvalidOperationException($"{type} cannot be shared."); // It would get a second owner.
            }

            if (type.IsSharedObject)
            {
                EmitCountAddress(ClassOf(type.IsNullable ? type.Element! : type), value, $"{value}.count");
                Functions.Append($"  call void {Runtime.Use(LlvmRuntime.ShareObject)}(ptr {value}, ptr {value}.count)\n");
                return;
            }

            Functions.Append(type.Kind == MirTypeKind.Struct
                ? $"  call void {ShareFunction(ClassOf(type))}({TypeName(type)} {value})\n"
                : $"  call void {Runtime.Use(LlvmRuntime.ShareText)}({LlvmRuntime.StringType} {value})\n");
        }

        /// <summary>The address of the number of shares of an object. Null has none, so the address of its number is wrong but not used.</summary>
        private void EmitCountAddress(MirClass type, string value, string register) =>
            Functions.Append($"  {register} = getelementptr {ClassName(type)}, ptr {value}, i32 0, i32 {LockIndex(type)}\n");

        /// <summary>
        /// Gives up a share of an object of a shared class, see ADR-0054. The result is the object if this was the last share, which the
        /// caller then frees, and otherwise null. For an object of another class, it is the object.
        /// </summary>
        private string EmitRelease(MirClass type, string value, string register)
        {
            if (!type.IsShared)
            {
                return value;
            }

            EmitCountAddress(type, value, $"{register}.count");
            Functions.Append($"  {register} = call ptr {Runtime.Use(LlvmRuntime.ReleaseObject)}(ptr {value}, ptr {register}.count)\n");
            return register;
        }

        private void EmitDropFunction(MirClass type)
        {
            if (!OwnsMore(type))
            {
                return;
            }

            Functions.Append($"\ndefine internal void {DropFunction(type)}(ptr {(type.IsShared ? "%share" : "%object")}) {{\nentry:\n");
            EmitRelease(type, "%share", "%object");
            Functions.Append($$"""
                  %missing = icmp eq ptr %object, null
                  br i1 %missing, label %done, label %free
                free:

                """.ReplaceLineEndings("\n"));
            for (int i = 0; i < type.Fields.Length; i++)
            {
                if (type.Fields[i].Type is var field && _shares.IsReleased(field))
                {
                    string owner = EmitLoadOwner(type, "%object", i, suffix: $"{i}");
                    EmitDrop(field, owner, $"%elements{i}");
                }
            }

            Functions.Append($"  call void {Runtime.Use(LlvmRuntime.Free)}(ptr %object)\n  br label %done\ndone:\n  ret void\n}}\n");
        }

        /// <summary>
        /// One function for a group of recursive classes, with one object of each as parameter. It keeps a list of the
        /// objects that it still has to free for each class, so it needs neither recursion nor memory.
        /// <para>
        /// The invariant: each object that the parameters own, directly or not, is in exactly one place. It is in one list, or an
        /// object in a list owns it, or it is freed. Taking an object out of its list, passing each of its owners on and freeing
        /// it keeps this true. An owner of a class of the group goes to a list, wherever it is in the object: in a field, in an
        /// array, or in a struct that is a part of the object (ADR-0030) or an element of such an array (ADR-0054). Everything else has a drop function of its own, and
        /// none of these leads back to this one, or its class would be in the group. A struct that leads back has a function that
        /// passes on what is in it, and that calls only the functions of the structs in it and of what comes after the group. So
        /// nested calls only go from a group to its structs, from a struct to its parts, and to groups after this one. Their depth
        /// depends on the types of the program and not on its objects.
        /// </para>
        /// </summary>
        private void EmitDropFunction(ImmutableArray<MirClass> group)
        {
            string parameters = string.Join(", ", group.Select((_, i) => $"ptr %object{i}"));
            Functions.Append($"\ndefine internal void {DropFunction(group[0])}({parameters}) {{\nentry:\n");
            bool hasStructs = group.Any(c => c.Fields.Any(f => _groups.LeadsBack(f.Type, group)));
            if (hasStructs)
            {
                Functions.Append($"  %pending = alloca [{group.Length} x ptr]\n"); // So that one address is enough for all lists.
            }

            for (int i = 0; i < group.Length; i++)
            {
                Functions.Append($"  %pending{i} = {(hasStructs ? $"getelementptr ptr, ptr %pending, i32 {i}" : "alloca ptr")}\n");
                string last = EmitRelease(group[i], $"%object{i}", $"%last{i}");
                Functions.Append($"  store ptr {last}, ptr %pending{i}\n");
            }

            Functions.Append("  br label %next0\n");
            for (int i = 0; i < group.Length; i++)
            {
                var type = group[i];
                Functions.Append($$"""
                    next{{i}}:
                      %current{{i}} = load ptr, ptr %pending{{i}}
                      %empty{{i}} = icmp eq ptr %current{{i}}, null
                      br i1 %empty{{i}}, label %next{{i + 1}}, label %free{{i}}
                    free{{i}}:
                      %link{{i}} = getelementptr {{ClassName(type)}}, ptr %current{{i}}, i32 0, i32 {{LinkIndex(type)}}
                      %rest{{i}} = load ptr, ptr %link{{i}}
                      store ptr %rest{{i}}, ptr %pending{{i}}

                    """.ReplaceLineEndings("\n"));
                EmitPassOn(type, $"%current{i}", group, prefix: $"{i}.", isPart: false);
                Functions.Append($"  call void {Runtime.Use(LlvmRuntime.Free)}(ptr %current{i})\n  br label %next0\n");
            }

            Functions.Append($"next{group.Length}:\n  ret void\n}}\n");
        }

        /// <summary>
        /// A function for a struct that leads back to the group, with the address of the struct in its object and that of the lists
        /// of the group. One function for each struct, and not its fields in each place that has it, keeps the module small.
        /// </summary>
        private void EmitPassOnFunction(MirClass type, ImmutableArray<MirClass> group)
        {
            Functions.Append($"\ndefine internal void {PassOnFunction(type)}(ptr %part, ptr %pending) {{\nentry:\n");
            EmitPassOn(type, "%part", group, prefix: "", isPart: true);
            Functions.Append("  ret void\n}\n");
        }

        /// <summary>A function that frees an object behind an interface as its class says, if there is an object, see ADR-0051.</summary>
        private void EmitInterfaceDropFunction(MirClass type) =>
            EmitByClass(type, $"{DropFunction(type)}(ptr %object)", c => EmitDrop(MirType.Owner(c.Id), "%object", $"%unused{c.Id.Index}"));

        /// <summary>
        /// A function for an interface that leads back to the group, with an object or null, and the address of the lists of the group.
        /// It adds an object of the group to the list of its class. No way leads from the other classes to the group, so their
        /// objects are freed at once.
        /// </summary>
        private void EmitInterfacePassOnFunction(MirClass type, ImmutableArray<MirClass> group) =>
            EmitByClass(type, $"{PassOnFunction(type)}(ptr %object, ptr %pending)", c =>
            {
                int member = group.IndexOf(c);
                if (member < 0)
                {
                    EmitDrop(MirType.Owner(c.Id), "%object", $"%unused{c.Id.Index}");
                    return;
                }

                Functions.Append($$"""
                      %list{{member}} = getelementptr ptr, ptr %pending, i32 {{member}}
                      %first{{member}} = load ptr, ptr %list{{member}}
                      %link{{member}} = getelementptr {{ClassName(c)}}, ptr %object, i32 0, i32 {{LinkIndex(c)}}
                      store ptr %first{{member}}, ptr %link{{member}}
                      store ptr %object, ptr %list{{member}}

                    """.ReplaceLineEndings("\n"));
            });

        /// <summary>A function that does something else for each class behind an interface, nothing for null, and fails for any other object.</summary>
        private void EmitByClass(MirClass type, string signature, Action<MirClass> emit)
        {
            ImmutableArray<MirClass> behind = [.. type.Implementers!.Value.Select(id => program.Classes[id.Index])];
            Runtime.Use(LlvmRuntime.UnexpectedClass);
            string cases = string.Concat(behind.Select(c => $"\n    i32 {NumberOf(c.Id)}, label %class{c.Id.Index}"));
            Functions.Append($$"""

                define internal void {{signature}} {
                entry:
                  %missing = icmp eq ptr %object, null
                  br i1 %missing, label %done, label %look
                look:
                  %number = load i32, ptr %object
                  switch i32 %number, label %unknown [{{cases}}
                  ]
                unknown:
                  call void @safesharp_fail_{{LlvmRuntime.UnexpectedClass}}(ptr null)
                  br label %unknown

                """.ReplaceLineEndings("\n"));
            foreach (var each in behind)
            {
                Functions.Append($"class{each.Id.Index}:\n");
                emit(each);
                Functions.Append("  br label %done\n");
            }

            Functions.Append("done:\n  ret void\n}\n");
        }

        /// <summary>
        /// Adds each object of the group that a part of an object owns to its list, and releases everything else in the part. A
        /// struct that leads back to the group must not be dropped as a whole: its drop function would call that of the group
        /// again, once for each object of a chain. So a function of its own does the same with its fields. They stay in the
        /// object, which is freed only after that.
        /// </summary>
        /// <param name="type">The class of the object, or the struct in it.</param>
        /// <param name="container">The address of the object or struct.</param>
        /// <param name="prefix">Makes the names of the registers unique in the function.</param>
        /// <param name="isPart">Whether this is the function of a struct, which has only the address of all lists.</param>
        private void EmitPassOn(MirClass type, string container, ImmutableArray<MirClass> group, string prefix, bool isPart)
        {
            for (int f = 0; f < type.Fields.Length; f++)
            {
                var field = type.Fields[f].Type;
                if (!_shares.IsReleased(field))
                {
                    continue;
                }

                string id = $"{prefix}{f}";
                if (_groups.LeadsBack(field, group) && field.Kind != MirTypeKind.Struct)
                {
                    // Objects behind an interface, each of which goes to the list of its class, or an array of these or of structs.
                    string hidden = EmitLoadOwner(type, container, f, id);
                    var known = field.IsNullable ? field.Element! : field;
                    if (known.Kind == MirTypeKind.Array && ClassGroups.Innermost(known).Kind == MirTypeKind.Struct)
                    {
                        EmitPassOnElements(known.Element!, hidden, id);
                    }
                    else if (known.Kind == MirTypeKind.Array)
                    {
                        EmitAddElements(known.Element!.Element!, program.Classes[ClassGroups.OwnedClass(known)!.Value.Index], "%pending", hidden, id);
                    }
                    else
                    {
                        Functions.Append($"  call void {PassOnFunction(ClassOf(known))}(ptr {hidden}, ptr %pending)\n");
                    }

                    continue;
                }

                if (_groups.LeadsBack(field, group))
                {
                    Functions.Append($"  %address{id} = getelementptr {ClassName(type)}, ptr {container}, i32 0, i32 {FieldIndex(type, f)}\n");
                    Functions.Append($"  call void {PassOnFunction(ClassOf(field))}(ptr %address{id}, ptr %pending)\n");
                    continue;
                }

                string owner = EmitLoadOwner(type, container, f, id);
                int member = ClassGroups.OwnedClass(field) is { } part ? group.IndexOf(program.Classes[part.Index]) : -1;
                if (member < 0)
                {
                    EmitDrop(field, owner, $"%elements{id}");
                    continue;
                }

                string list = $"%pending{member}";
                if (isPart)
                {
                    list = $"%list{id}";
                    Functions.Append($"  {list} = getelementptr ptr, ptr %pending, i32 {member}\n");
                }

                if (field.IsNullable ? field.Element!.Kind == MirTypeKind.Array : field.Kind == MirTypeKind.Array)
                {
                    EmitAddElements((field.IsNullable ? field.Element! : field).Element!.Element!, group[member], list, owner, id);
                    continue;
                }

                owner = EmitRelease(group[member], owner, $"%last{id}");
                Functions.Append($$"""
                      %missing{{id}} = icmp eq ptr {{owner}}, null
                      br i1 %missing{{id}}, label %added{{id}}, label %add{{id}}
                    add{{id}}:
                      %first{{id}} = load ptr, ptr {{list}}
                      %link{{id}} = getelementptr {{ClassName(group[member])}}, ptr {{owner}}, i32 0, i32 {{LinkIndex(group[member])}}
                      store ptr %first{{id}}, ptr %link{{id}}
                      store ptr {{owner}}, ptr {{list}}
                      br label %added{{id}}
                    added{{id}}:

                    """.ReplaceLineEndings("\n"));
            }
        }

        /// <summary>
        /// Adds the elements of an array of objects of the group to the list of objects that are still to be freed, and
        /// frees the array, see ADR-0026. So a tree whose nodes have an array of children is freed without recursion. If the
        /// elements are arrays themselves, it does the same with each of them.
        /// </summary>
        /// <param name="element">The type of the elements that are not null: the class, or an array that leads to it.</param>
        /// <param name="type">The class of the group, or an interface that leads back to it.</param>
        /// <param name="list">The address of the list of the class, or of all lists for an interface.</param>
        private void EmitAddElements(MirType element, MirClass type, string list, string array, string id)
        {
            bool isArray = element.Kind == MirTypeKind.Array;
            string address = isArray ? $"%inner{id}" : $"%item{id}";
            string slot = TypeName(element);
            Functions.Append($$"""
                  %elements{{id}} = extractvalue {{LlvmRuntime.ArrayType}} {{array}}, 0
                  %length{{id}} = extractvalue {{LlvmRuntime.ArrayType}} {{array}}, 1
                  br label %start{{id}}
                start{{id}}:
                  br label %test{{id}}
                test{{id}}:
                  %index{{id}} = phi i32 [ 0, %start{{id}} ], [ %following{{id}}, %step{{id}} ]
                  %more{{id}} = icmp slt i32 %index{{id}}, %length{{id}}
                  br i1 %more{{id}}, label %element{{id}}, label %freed{{id}}
                element{{id}}:
                  %slot{{id}} = getelementptr {{slot}}, ptr %elements{{id}}, i32 %index{{id}}
                  %item{{id}} = load {{slot}}, ptr %slot{{id}}

                """.ReplaceLineEndings("\n"));
            if (isArray)
            {
                Functions.Append($"  {address} = extractvalue {LlvmRuntime.ArrayType} %item{id}, 0\n");
            }
            else
            {
                address = EmitRelease(type, address, $"%last{id}");
            }

            Functions.Append($$"""
                  %missing{{id}} = icmp eq ptr {{address}}, null
                  br i1 %missing{{id}}, label %step{{id}}, label %add{{id}}
                add{{id}}:

                """.ReplaceLineEndings("\n"));
            if (isArray)
            {
                EmitAddElements(element.Element!.Element!, type, list, $"%item{id}", $"{id}.e");
            }
            else if (type.IsInterface)
            {
                Functions.Append($"  call void {PassOnFunction(type)}(ptr %item{id}, ptr {list})\n");
            }
            else
            {
                Functions.Append($$"""
                      %first{{id}} = load ptr, ptr {{list}}
                      %link{{id}} = getelementptr {{ClassName(type)}}, ptr {{address}}, i32 0, i32 {{LinkIndex(type)}}
                      store ptr %first{{id}}, ptr %link{{id}}
                      store ptr {{address}}, ptr {{list}}

                    """.ReplaceLineEndings("\n"));
            }

            Functions.Append($$"""
                  br label %step{{id}}
                step{{id}}:
                  %following{{id}} = add i32 %index{{id}}, 1
                  br label %test{{id}}
                freed{{id}}:
                  call void {{Runtime.Use(LlvmRuntime.Free)}}(ptr %elements{{id}})

                """.ReplaceLineEndings("\n"));
        }

        /// <summary>
        /// Passes on what is in the elements of an array of structs that lead back to the group, and frees the array. The function of
        /// the struct does the first, and it adds to the lists as for a struct in a field. If the elements are arrays themselves,
        /// this does the same with each of them. A missing array has no elements.
        /// </summary>
        /// <param name="element">The struct, or an array that leads to it.</param>
        private void EmitPassOnElements(MirType element, string array, string id)
        {
            var type = element.IsNullable ? element.Element! : element;
            Functions.Append($$"""
                  %elements{{id}} = extractvalue {{LlvmRuntime.ArrayType}} {{array}}, 0
                  %length{{id}} = extractvalue {{LlvmRuntime.ArrayType}} {{array}}, 1
                  br label %start{{id}}
                start{{id}}:
                  br label %test{{id}}
                test{{id}}:
                  %index{{id}} = phi i32 [ 0, %start{{id}} ], [ %following{{id}}, %step{{id}} ]
                  %more{{id}} = icmp slt i32 %index{{id}}, %length{{id}}
                  br i1 %more{{id}}, label %element{{id}}, label %freed{{id}}
                element{{id}}:
                  %slot{{id}} = getelementptr {{TypeName(type)}}, ptr %elements{{id}}, i32 %index{{id}}

                """.ReplaceLineEndings("\n"));
            if (type.Kind == MirTypeKind.Array)
            {
                Functions.Append($"  %item{id} = load {LlvmRuntime.ArrayType}, ptr %slot{id}\n");
                EmitPassOnElements(type.Element!, $"%item{id}", $"{id}.e");
            }
            else
            {
                Functions.Append($"  call void {PassOnFunction(ClassOf(type))}(ptr %slot{id}, ptr %pending)\n");
            }

            Functions.Append($$"""
                  br label %step{{id}}
                step{{id}}:
                  %following{{id}} = add i32 %index{{id}}, 1
                  br label %test{{id}}
                freed{{id}}:
                  call void {{Runtime.Use(LlvmRuntime.Free)}}(ptr %elements{{id}})

                """.ReplaceLineEndings("\n"));
        }

        /// <summary>
        /// For each type of the elements of an array that is freed somewhere: a function that frees the elements in the order
        /// of their indices, and then the array, see ADR-0026.
        /// </summary>
        public void EmitArrayDropFunctions()
        {
            // Freeing an array of arrays also needs the function for the inner ones, so those come later.
            var emitted = new HashSet<MirType>();
            while (_arrayDrops.Except(emitted).OrderByDescending(Depth).ThenBy(t => ClassGroups.OwnedClass(t)?.Index ?? -1).ThenBy(t => $"{t}", StringComparer.Ordinal).FirstOrDefault() is { } type)
            {
                emitted.Add(type);
                Functions.Append($$"""

                    define internal void {{ArrayDropFunction(type)}}(ptr %elements, i32 %length) {
                    entry:
                      br label %test
                    test:
                      %index = phi i32 [ 0, %entry ], [ %following, %element ]
                      %more = icmp slt i32 %index, %length
                      br i1 %more, label %element, label %done
                    element:
                      %slot = getelementptr {{TypeName(type)}}, ptr %elements, i32 %index
                      %item = load {{TypeName(type)}}, ptr %slot

                    """.ReplaceLineEndings("\n"));
                EmitDrop(MirType.Nullable(type), "%item", "%inner");
                Functions.Append($$"""
                      %following = add i32 %index, 1
                      br label %test
                    done:
                      call void {{Runtime.Use(LlvmRuntime.Free)}}(ptr %elements)
                      ret void
                    }

                    """.ReplaceLineEndings("\n"));
            }

            static int Depth(MirType type) => type.Element is { } element ? 1 + Depth(element) : 0;
        }

        /// <param name="suffix">Makes the names of the registers unique in the function.</param>
        private string EmitLoadOwner(MirClass type, string container, int field, string suffix)
        {
            Functions.Append($"  %address{suffix} = getelementptr {ClassName(type)}, ptr {container}, i32 0, i32 {FieldIndex(type, field)}\n");
            Functions.Append($"  %owner{suffix} = load {TypeName(type.Fields[field].Type)}, ptr %address{suffix}\n");
            return $"%owner{suffix}";
        }

        /// <summary>Frees an owner, which can be null if its type says so, or releases a share of a string.</summary>
        /// <param name="register">A free register name, for arrays.</param>
        public void EmitDrop(MirType type, string owner, string register)
        {
            if (type.IsNullable)
            {
                type = type.Element!;
            }

            if (type.IsText)
            {
                Functions.Append($"  call void {Runtime.Use(LlvmRuntime.ReleaseText)}({LlvmRuntime.StringType} {owner})\n");
                return;
            }

            if (type.Kind == MirTypeKind.Struct)
            {
                Functions.Append($"  call void {DropFunction(ClassOf(type))}({TypeName(type)} {owner})\n");
                return;
            }

            if (type is { Kind: MirTypeKind.Array, Element: { } released } && _shares.IsReleased(released))
            {
                if (_shares.IsMovedStruct(released))
                {
                    // The groups of classes do not look through such an array, so this could need a nested call for each object.
                    throw new InvalidOperationException($"{type} has elements that move.");
                }

                // An array of objects, arrays or strings frees its elements first.
                var element = released.IsNullable ? released.Element! : released;
                _arrayDrops.Add(element);
                Functions.Append($"  {register} = extractvalue {LlvmRuntime.ArrayType} {owner}, 0\n");
                Functions.Append($"  {register}.length = extractvalue {LlvmRuntime.ArrayType} {owner}, 1\n");
                Functions.Append($"  call void {ArrayDropFunction(element)}(ptr {register}, i32 {register}.length)\n");
                return;
            }

            if (type.Kind == MirTypeKind.Array)
            {
                Functions.Append($"  {register} = extractvalue {LlvmRuntime.ArrayType} {owner}, 0\n");
                owner = register;
            }

            if (type.Kind == MirTypeKind.Owner && ClassOf(type) is { IsInterface: true } hidden)
            {
                Functions.Append($"  call void {DropFunction(hidden)}(ptr {owner})\n");
            }
            else if (type.Kind is MirTypeKind.Owner or MirTypeKind.Shared && OwnsMore(ClassOf(type)))
            {
                var dropped = ClassOf(type);
                ImmutableArray<MirClass> group = _groups.IsRecursive(dropped) ? _groups.GroupOf(dropped) : [dropped];
                string arguments = string.Join(", ", group.Select(m => $"ptr {(m == dropped ? owner : "null")}"));
                Functions.Append($"  call void {DropFunction(group[0])}({arguments})\n");
            }
            else
            {
                Functions.Append($"  call void {Runtime.Use(LlvmRuntime.Free)}(ptr {owner})\n"); // Does nothing for null.
            }
        }

        public void EmitMain()
        {
            var entryPoint = program.Methods[program.EntryPoint.Index];
            if (target == NativeTarget.LinuxX64)
            {
                EmitMainThread(entryPoint);
                return;
            }

            Runtime.Use(LlvmRuntime.KeepStackForOverflow);

            // The C runtime then splits the command line as it does for .NET, and gives the arguments in UTF-16, see ADR-0045.
            EmitStartOfMain("wmain");
            foreach (string start in LlvmRuntime.StartFunctions.Where(Runtime.IsUsed))
            {
                Functions.Append($"  call void {Runtime.Use(start)}()\n");
            }

            Functions.Append(entryPoint.ReturnType == MirType.Void
                ? $"  call void {Symbol(entryPoint)}()\n  ret i32 0\n}}\n"
                : $"  %status = call i32 {Symbol(entryPoint)}()\n  ret i32 %status\n}}\n");
        }

        /// <summary>
        /// On Linux, main runs the program on a thread with the stack of Windows (ADR-0015, step 5). The thread can fail to
        /// start with a message, so SIGPIPE is ignored first, as in every program that writes. A program that allocates
        /// keeps the heap of the first thread.
        /// </summary>
        private void EmitMainThread(MirMethod entryPoint)
        {
            string run = Runtime.Use(LlvmRuntime.RunMainThread);
            // Each thread needs a heap of its own, or all would wait for one.
            if (Runtime.IsUsed(LlvmRuntime.Allocate) && !Runtime.HasThreads)
            {
                Runtime.Use(LlvmRuntime.UseOneHeap);
            }

            EmitStartOfMain("main");
            foreach (string start in LlvmRuntime.StartFunctions.Where(Runtime.IsUsed))
            {
                Functions.Append($"  call void {Runtime.Use(start)}()\n");
            }

            Functions.Append($"  %status = call i32 {run}(ptr @safesharp_main_thread)\n  ret i32 %status\n}}\n");
            Functions.Append("\ndefine internal ptr @safesharp_main_thread(ptr %status) {\nentry:\n");
            Functions.Append(entryPoint.ReturnType == MirType.Void
                ? $"  call void {Symbol(entryPoint)}()\n  store i32 0, ptr %status\n  ret ptr null\n}}\n"
                : $"  %result = call i32 {Symbol(entryPoint)}()\n  store i32 %result, ptr %status\n  ret ptr null\n}}\n");
        }

        /// <param name="nameWithArguments">What the C runtime calls if the program wants its arguments.</param>
        private void EmitStartOfMain(string nameWithArguments)
        {
            Functions.Append(Runtime.IsUsed(LlvmRuntime.Arguments)
                ? $"\ndefine i32 @{nameWithArguments}(i32 %count, ptr %arguments) {{\nentry:\n  store i32 %count, ptr @safesharp_arguments_length\n  store ptr %arguments, ptr @safesharp_arguments\n"
                : "\ndefine i32 @main() {\nentry:\n");
        }

        private bool OwnsMore(MirClass type) => type.IsShared || type.Fields.Any(f => _shares.IsReleased(f.Type));

        /// <summary>No method name contains a space before its first '('.</summary>
        private static string DropFunction(MirClass type) => "@" + Quote($"drop {type.Name}");

        private static string PassOnFunction(MirClass type) => "@" + Quote($"pass on {type.Name}");

        private static string ShareFunction(MirClass type) => "@" + Quote($"share {type.Name}");

        private string ArrayDropFunction(MirType element) => "@" + Quote($"drop {NameOf(element)}[]");

        private string NameOf(MirType type) => type.Kind switch
        {
            MirTypeKind.Owner or MirTypeKind.Shared or MirTypeKind.Struct => ClassOf(type).Name,
            MirTypeKind.Nullable => $"{NameOf(type.Element!)}?",
            MirTypeKind.Array => $"{NameOf(type.Element!)}[]",
            MirTypeKind.String => "a string", // Not the name of a class.
            _ => $"{type}",
        };
    }

    private sealed class MethodEmitter(Module module, MirMethod method)
    {
        private readonly StringBuilder _text = module.Functions;
        private int _nextRegister;

        /// <summary>
        /// The place that a failure of the current statement names, see ADR-0046. Methods of the library get it from their caller, as
        /// their last argument.
        /// </summary>
        private string At => method.IsOfLibrary ? "%at" : module.Place(_span);
        private SourceSpan? _span;

        /// <summary>A call of a method of the program or library, whose arguments have their types.</summary>
        private string CallOf(MirMethod callee, string arguments) =>
            $"call {module.TypeName(callee.ReturnType)} {Symbol(callee)}({arguments}{(!callee.IsOfLibrary ? "" : arguments.Length > 0 ? $", ptr {At}" : $"ptr {At}")})";

        /// <summary>
        /// The verifier compared the signatures of the method and its target. A reference is the address of a place, for objects as well,
        /// so each argument fits the parameter of the target.
        /// </summary>
        private void EmitTrusted(MirTrustedBody trusted)
        {
            var target = module.Program.Methods[trusted.Target.Index];
            if (trusted is MirStartedCall)
            {
                EmitStarted(target);
                return;
            }

            if (trusted is MirParallelCall)
            {
                string start = "@" + Quote($"thread {method.Name}");
                string given = module.TypeName(method.Locals[3].Type);
                string address = "%arg3";
                if (given != "ptr")
                {
                    address = "%lent";
                    _text.Append($"  %lent = alloca {given}\n  store {given} %arg3, ptr %lent\n");
                }

                _text.Append($$"""
                      %shared = alloca { ptr, ptr }
                      %second = getelementptr { ptr, ptr }, ptr %shared, i32 0, i32 1
                      store ptr %arg2, ptr %shared
                      store ptr {{address}}, ptr %second
                      call void {{module.Runtime.Use(LlvmRuntime.RunThreads)}}(i32 %arg1, ptr {{start}}, ptr %shared, ptr %at)
                      ret void
                    }

                    define internal {{LlvmRuntime.ThreadResult(module.Target)}} {{start}}(ptr %start) {
                    entry:

                    """.ReplaceLineEndings("\n"));
                foreach (string each in LlvmRuntime.ThreadStartFunctions(module.Target))
                {
                    _text.Append($"  call void {module.Runtime.Use(each)}()\n");
                }

                _text.Append($$"""
                      %number_address = getelementptr {{LlvmRuntime.ThreadStart}}, ptr %start, i32 0, i32 1
                      %shared = load ptr, ptr %start
                      %number = load i32, ptr %number_address
                      %second = getelementptr { ptr, ptr }, ptr %shared, i32 0, i32 1
                      %work = load ptr, ptr %shared
                      %given = load ptr, ptr %second
                    {{(given == "ptr" ? "" : $"  %value = load {given}, ptr %given\n")}}  {{CallOf(target, $"ptr %work, i32 %number, {given} {(given == "ptr" ? "%given" : "%value")}")}}
                      ret {{LlvmRuntime.ThreadResult(module.Target)}} {{(module.Target == NativeTarget.WindowsX64 ? "0" : "null")}}
                    }

                    """.ReplaceLineEndings("\n"));
                return;
            }

            var type = module.ClassOf(method.Locals[1].Type.Element!);
            _text.Append($$"""
                  %object = load ptr, ptr %arg1
                  call void {{module.Runtime.Use(LlvmRuntime.CheckProven)}}(ptr %object, ptr %at)
                  %content = getelementptr {{ClassName(type)}}, ptr %object, i32 0, i32 0
                  %lock = getelementptr {{ClassName(type)}}, ptr %object, i32 0, i32 {{module.LockIndex(type)}}
                  call void {{module.Runtime.Use(LlvmRuntime.EnterLock)}}(ptr %lock, ptr %at)

                """.ReplaceLineEndings("\n"));
            if (trusted is MirLockedCall { Test: { } test })
            {
                var testMethod = module.Program.Methods[test.Index];
                string tested = module.TypeName(testMethod.Locals[2].Type);
                _text.Append($$"""
                      br label %try
                    try:
                    {{(tested == "ptr" ? "" : $"  %value = load {tested}, ptr %content\n")}}  %possible = {{CallOf(testMethod, $"ptr %arg2, {tested} {(tested == "ptr" ? "%content" : "%value")}")}}
                      br i1 %possible, label %change, label %wait
                    wait:
                      call void {{module.Runtime.Use(LlvmRuntime.WaitForChange)}}(ptr %lock)
                      br label %try
                    change:

                    """.ReplaceLineEndings("\n"));
            }

            _text.Append($"  {CallOf(target, "ptr %arg2, ptr %content")}\n");
            _text.Append($"  call void {module.Runtime.Use(LlvmRuntime.LeaveLock)}(ptr %lock)\n  ret void\n}}\n");
        }

        /// <summary>The object goes to the target on the new thread, which owns it from then on.</summary>
        private void EmitStarted(MirMethod target)
        {
            string start = "@" + Quote($"thread {method.Name}");
            string result = LlvmRuntime.ThreadResult(module.Target);
            var worker = module.ClassOf(method.ReturnType);
            _text.Append($"  %worker = call ptr {module.Runtime.Use(LlvmRuntime.Allocate)}(i64 {module.SizeOf(worker.Type)})\n");
            _text.Append($"  %handle = call i64 {module.Runtime.Use(LlvmRuntime.StartThread)}(ptr {start}, ptr %arg1)\n");
            _text.Append($"  %address = getelementptr {ClassName(worker)}, ptr %worker, i32 0, i32 0\n  store i64 %handle, ptr %address\n  ret ptr %worker\n}}\n");
            _text.Append($"\ndefine internal {result} {start}(ptr %start) {{\nentry:\n");
            foreach (string each in LlvmRuntime.ThreadStartFunctions(module.Target))
            {
                _text.Append($"  call void {module.Runtime.Use(each)}()\n");
            }

            // Whoever started the thread is no longer there, so a failure outside the program's own code has no place.
            _text.Append($"  %object = load ptr, ptr %start\n  call void {Symbol(target)}(ptr %object{(target.IsOfLibrary ? ", ptr null" : "")})\n");
            _text.Append($"  ret {result} {(module.Target == NativeTarget.WindowsX64 ? "0" : "null")}\n}}\n");
        }

        public void Emit()
        {
            var parameters = method.Locals.Skip(1).Take(method.ParameterCount).ToArray();
            string signature = string.Join(", ", parameters.Select(p => $"{module.TypeName(p.Type)} %arg{p.Id.Index}").Concat(method.IsOfLibrary ? ["ptr %at"] : []));
            _text.Append($"\ndefine internal {module.TypeName(method.ReturnType)} {Symbol(method)}({signature}) {{\nentry:\n");
            if (method.Trusted is { } trusted)
            {
                EmitTrusted(trusted);
                return;
            }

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
                var statements = method.Blocks[i].Statements;
                bool hasOutput = false;
                bool isSwitched = false;
                for (int s = 0; s < statements.Length; s++)
                {
                    bool isError = statements[s] is MirStatement.Write { IsError: true } or MirStatement.WriteLineEnd { IsError: true };
                    // One call of the program keeps the output until all of it is written.
                    if (module.Runtime.HasThreads && !hasOutput && statements[s] is (MirStatement.Write or MirStatement.WriteLineEnd))
                    {
                        CallRuntime(LlvmRuntime.LockOutput, "");
                        hasOutput = true;
                    }

                    if (isError && !isSwitched)
                    {
                        CallRuntime(LlvmRuntime.SwitchOutput, "i32 2");
                        isSwitched = true;
                    }

                    EmitStatement(statements[s]);

                    // A line end cannot fail, and freeing a string before it neither, so it can share the system call. Anything else
                    // could, or could take time.
                    if (statements[s] is MirStatement.Write or MirStatement.WriteLineEnd
                        && (statements.Skip(s + 1).SkipWhile(n => n is MirStatement.Drop { Owner: var text } && TypeOf(text).IsText).FirstOrDefault() is not MirStatement.WriteLineEnd { IsError: var continues } || continues != isError))
                    {
                        CallRuntime(LlvmRuntime.FlushOutput, "");
                        if (isSwitched)
                        {
                            CallRuntime(LlvmRuntime.SwitchOutput, "i32 1");
                            isSwitched = false;
                        }

                        if (hasOutput)
                        {
                            CallRuntime(LlvmRuntime.UnlockOutput, "");
                            hasOutput = false;
                        }
                    }
                }

                EmitTerminator(new BlockId(i), method.Blocks[i].Terminator);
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
            MirOperand.ConstString or MirOperand.LineEnd => MirType.String,
            MirOperand.ConstZero constant => constant.Type,
            MirOperand.ConstNull constant => constant.Type,
            _ => throw new InvalidOperationException($"Unknown operand {operand.GetType().Name}."),
        };

        private MirType Project(MirType type, MirProjection projection) => projection switch
        {
            MirProjection.Field field => module.ClassOf(type).Fields[field.Id.Index].Type,
            MirProjection.Index when type == MirType.String => MirType.Char,
            MirProjection.As known => MirType.Owner(known.Class),
            _ => type.Element ?? throw new InvalidOperationException($"{type} has no {projection}."),
        };

        /// <summary>
        /// Computes the address of a place. Checks its indexes and owners on the way, so there is no address of a part that
        /// does not exist.
        /// </summary>
        private (string Address, MirType Type) Locate(Place place)
        {
            string address = Slot(place.Root);
            var type = TypeOf(place.Root);
            foreach (var projection in place.Path)
            {
                switch (projection)
                {
                    case MirProjection.Referent when Module.IsLentText(type) || type.IsSpan:
                        break; // The string or slice is in the reference.

                    case MirProjection.Referent:
                        address = Compute($"load ptr, ptr {address}");
                        break;

                    case MirProjection.Field field:
                        string container = type.Kind is MirTypeKind.Owner or MirTypeKind.Shared ? Compute($"load ptr, ptr {address}") : address;
                        address = Compute($"getelementptr {ClassName(module.ClassOf(type))}, ptr {container}, i32 0, i32 {module.FieldIndex(module.ClassOf(type), field.Id.Index)}");
                        break;

                    case MirProjection.Index index:
                        string elementType = module.StorageTypeName(Project(type, projection));
                        string array = Compute($"load {module.TypeName(type)}, ptr {address}");
                        string elements = Compute($"extractvalue {module.TypeName(type)} {array}, 0");
                        string length = Compute($"extractvalue {module.TypeName(type)} {array}, 1");
                        string position = Compute($"load i32, ptr {Slot(index.Local)}");
                        string offset = CallRuntime("i64", LlvmRuntime.CheckIndex, $"i32 {length}, i32 {position}, ptr {At}");
                        address = Compute($"getelementptr {elementType}, ptr {elements}, i64 {offset}");
                        break;

                    case MirProjection.NonNull nonNull:
                        // The owner stays where it is. Only its type changes.
                        RequireObject(type, Compute($"load {module.TypeName(type)}, ptr {address}"), nonNull.IsAsserted);
                        break;

                    case MirProjection.As known:
                        RequireClass(Compute($"load ptr, ptr {address}"), known.Class);
                        break;

                    default:
                        throw new InvalidOperationException($"Unknown projection {projection}.");
                }

                type = Project(type, projection);
            }

            return (address, type);
        }

        /// <summary>A reference to a place.</summary>
        private string Lend(Place place, bool isExclusive)
        {
            var (address, type) = Locate(place);
            return !isExclusive && type.IsText ? Compute($"load {module.TypeName(type)}, ptr {address}") : address;
        }

        /// <summary>The address of the object or of the elements of an array.</summary>
        private string AddressOf(MirType owner, string value) => owner.Element?.Kind is MirTypeKind.Array or MirTypeKind.String
            ? Compute($"extractvalue {LlvmRuntime.ArrayType} {value}, 0")
            : value;

        /// <param name="type">Of the value, which can be null.</param>
        /// <param name="isAsserted">Whether the program makes the claim, and not the compiler.</param>
        private void RequireObject(MirType type, string value, bool isAsserted)
        {
            string address = AddressOf(type, value);
            CallRuntime(isAsserted ? LlvmRuntime.CheckAsserted : LlvmRuntime.CheckProven, $"ptr {address}, ptr {At}");
        }

        private void RequireClass(string value, ClassId type) => CallRuntime(LlvmRuntime.CheckClass, $"ptr {value}, i32 {Module.NumberOf(type)}, ptr {At}");

        /// <summary>Returns a register or constant, without its type.</summary>
        private string Load(MirOperand operand) => operand switch
        {
            MirOperand.Copy copy => Load(copy.Place),
            MirOperand.Move move => Load(new Place(move.Source)),
            MirOperand.ConstInteger constant => ToLiteral(constant),
            MirOperand.ConstFloating constant => ToLiteral(constant),
            MirOperand.ConstBool constant => constant.Value ? "true" : "false",
            MirOperand.ConstString constant => module.StringConstant(constant.Value),
            MirOperand.LineEnd => module.StringConstant(module.Target.LineEnd),
            MirOperand.ConstZero or MirOperand.ConstNull => "zeroinitializer",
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
            _span = statement switch
            {
                MirStatement.Assign a => a.Span,
                MirStatement.Replace r => r.Span,
                MirStatement.Check c => c.Span,
                MirStatement.Rebind r => r.Span,
                MirStatement.Close c => c.Span,
                MirStatement.Split s => s.Span,
                _ => null,
            };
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

                case MirStatement.Check check:
                    Locate(check.Place);
                    break;

                case MirStatement.Rebind rebind:
                    string part = Lend(rebind.Place, TypeOf(rebind.Reference).Kind == MirTypeKind.ExclusiveReference);
                    _text.Append($"  store {module.TypeName(TypeOf(rebind.Reference))} {part}, ptr {Slot(rebind.Reference)}\n");
                    break;

                case MirStatement.Write write:
                    EmitWrite(write.Values);
                    break;

                case MirStatement.WriteLineEnd:
                    EmitWrite([new MirOperand.LineEnd()]);
                    break;

                case MirStatement.Drop drop:
                    string owner = Load(new Place(drop.Owner));
                    module.EmitDrop(TypeOf(drop.Owner), owner, NewRegister());
                    break;

                case MirStatement.Close close:
                    EmitClose(close.Owner);
                    break;

                case MirStatement.Split split:
                    EmitSplit(split);
                    break;

                case MirStatement.StorageDead:
                    break; // A reference owns nothing, so the end of its loan needs no code.

                default:
                    throw new InvalidOperationException($"Unknown statement {statement.GetType().Name}.");
            }
        }

        /// <summary>
        /// The address and number of the elements of a range, after a check that they exist. No address leaves the memory of the elements,
        /// except the one right after them, which a range without elements can have.
        /// </summary>
        private string EmitRange(Place source, MirOperand? start, MirOperand? length)
        {
            string type = LlvmRuntime.ArrayType;
            string whole = Load(source);
            if (start is null && length is null)
            {
                return whole;
            }

            string available = Compute($"extractvalue {type} {whole}, 1");
            string first = start is null ? "0" : Load(start);
            string count = length is null ? Compute($"sub i32 {available}, {first}") : Load(length);
            CallRuntime(LlvmRuntime.CheckSlice, $"i32 {available}, i32 {first}, i32 {count}, ptr {At}");
            return Range(source, whole, first, count);
        }

        private string Range(Place source, string whole, string first, string count)
        {
            string elements = Compute($"extractvalue {LlvmRuntime.ArrayType} {whole}, 0");
            string address = Compute($"getelementptr {module.StorageTypeName(Project(TypeOf(new MirOperand.Copy(source)), new MirProjection.Index(default)))}, ptr {elements}, i32 {first}");
            string range = Compute($"insertvalue {LlvmRuntime.ArrayType} zeroinitializer, ptr {address}, 0");
            return Compute($"insertvalue {LlvmRuntime.ArrayType} {range}, i32 {count}, 1");
        }

        private void EmitSplit(MirStatement.Split split)
        {
            string whole = Load(split.Source);
            string position = Load(split.Position);
            string available = Compute($"extractvalue {LlvmRuntime.ArrayType} {whole}, 1");
            string rest = Compute($"sub i32 {available}, {position}");
            CallRuntime(LlvmRuntime.CheckSlice, $"i32 {available}, i32 {position}, i32 {rest}, ptr {At}");
            Store(new Place(split.First), Range(split.Source, whole, "0", position));
            Store(new Place(split.Second), Range(split.Source, whole, position, rest));
        }

        /// <summary>
        /// The verifier ensures that the first field is the handle, unless the program has already disposed the object. The runtime does
        /// nothing for null.
        /// </summary>
        private void EmitClose(LocalId local)
        {
            var type = TypeOf(local);
            string resource = Load(new Place(local));
            var closed = module.ClassOf(type.IsNullable ? type.Element! : type);
            if (!closed.IsDisposable)
            {
                CallRuntime(closed.IsThread ? LlvmRuntime.JoinThread : LlvmRuntime.CloseFile, $"ptr {resource}");
            }

            module.EmitDrop(type, resource, NewRegister());
        }

        /// <summary>The runtime compares the part of the array with its length before the system gets its address.</summary>
        private string EmitTransfer(MirRvalue.Transfer transfer)
        {
            string handle = Load(transfer.Handle);
            string buffer = Load(transfer.Buffer);
            string start = Load(transfer.Start);
            string count = Load(transfer.Count);
            return CallRuntime(
                "i32",
                transfer.IsWrite ? LlvmRuntime.WriteFile : LlvmRuntime.ReadFile,
                $"i64 {handle}, {LlvmRuntime.ArrayType} {buffer}, i32 {start}, i32 {count}, ptr {At}");
        }

        private void EmitWrite(ImmutableArray<MirOperand> operands)
        {
            string[] values = [.. operands.Select(Load)];
            foreach (var (operand, value) in operands.Zip(values))
            {
                EmitWrite(TypeOf(operand), value);
            }
        }

        private void EmitWrite(MirType type, string value)
        {
            switch (type.IsText ? MirTypeKind.String : type.Kind)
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

        /// <summary>Measures every piece, creates a string of the length of all, and then stores the pieces one after the other.</summary>
        private string EmitJoin(MirRvalue.Join join)
        {
            string total = "0";
            var pieces = join.Pieces.Select(Measure).ToArray();
            foreach (var (length, _) in pieces)
            {
                total = Compute($"add i64 {total}, {Compute($"zext i32 {length} to i64")}");
            }

            string text = CallRuntime(LlvmRuntime.StringType, LlvmRuntime.CreateText, $"i64 {total}");
            string target = Compute($"extractvalue {LlvmRuntime.StringType} {text}, 0");
            foreach (var (length, append) in pieces)
            {
                append(target);
                target = Compute($"getelementptr i16, ptr {target}, i32 {length}");
            }

            return text;
        }

        /// <returns>The number of characters of a piece, and what stores them at an address.</returns>
        private (string Length, Action<string> Append) Measure(MirPiece piece)
        {
            if (piece.Characters is { } place)
            {
                string source = Load(place);
                string characters = Compute($"extractvalue {LlvmRuntime.StringType} {source}, 0");
                string available = Compute($"extractvalue {LlvmRuntime.StringType} {source}, 1");
                if (piece is not MirPiece.Slice slice)
                {
                    return (available, Copy(characters, available));
                }

                string start = Load(slice.Start);
                string length = Load(slice.Length);
                CallRuntime(LlvmRuntime.CheckSlice, $"i32 {available}, i32 {start}, i32 {length}, ptr {At}");
                return (length, Copy(Compute($"getelementptr i16, ptr {characters}, i32 {start}"), length));
            }

            var operand = ((MirPiece.Value)piece).Operand;
            var type = TypeOf(operand);
            string value = Load(operand);
            switch (type.IsText ? MirTypeKind.String : type.Kind)
            {
                case MirTypeKind.String: // Null has no characters.
                    string count = Compute($"extractvalue {LlvmRuntime.StringType} {value}, 1");
                    return (count, Copy(Compute($"extractvalue {LlvmRuntime.StringType} {value}, 0"), count));

                case MirTypeKind.Char:
                    return ("1", target => _text.Append($"  store i16 {value}, ptr {target}\n"));

                case MirTypeKind.Bool:
                    return (Compute($"select i1 {value}, i32 4, i32 5"), target => CallRuntime(LlvmRuntime.AppendBool, $"ptr {target}, i1 {value}"));

                default:
                    // The magnitude of the smallest number is right as an unsigned one.
                    string wide = EmitConversion(value, type, type.IsSigned ? MirType.Int64 : MirType.UInt64);
                    string isNegative = type.IsSigned ? Compute($"icmp slt i64 {wide}, 0") : "false";
                    string magnitude = type.IsSigned ? Compute($"select i1 {isNegative}, i64 {Compute($"sub i64 0, {wide}")}, i64 {wide}") : wide;
                    string digits = CallRuntime("i32", LlvmRuntime.MeasureInteger, $"i64 {magnitude}, i1 {isNegative}");
                    return (digits, target => CallRuntime(LlvmRuntime.AppendInteger, $"ptr {target}, i64 {magnitude}, i1 {isNegative}, i32 {digits}"));
            }

            Action<string> Copy(string characters, string length) =>
                target => CallRuntime(LlvmRuntime.AppendCharacters, $"ptr {target}, ptr {characters}, i32 {length}");
        }

        private string EmitRvalue(MirRvalue value)
        {
            switch (value)
            {
                case MirRvalue.Use use:
                    return Load(use.Operand);

                case MirRvalue.Share share:
                    var (shared, sharedType) = Locate(share.Place);
                    string text = Compute($"load {module.TypeName(sharedType)}, ptr {shared}");
                    module.EmitShare(sharedType, text);
                    return text;

                case MirRvalue.Join join:
                    return EmitJoin(join);

                case MirRvalue.Repeat repeat:
                    string character = Load(repeat.Character);
                    return CallRuntime(LlvmRuntime.StringType, LlvmRuntime.RepeatCharacter, $"i16 {character}, i32 {Load(repeat.Count)}, ptr {At}");

                case MirRvalue.Construct construct:
                    return EmitConstruct(construct);

                case MirRvalue.AllocateArray allocate:
                    string requested = Load(allocate.Length);
                    return allocate.Element == MirType.String
                        ? CallRuntime(LlvmRuntime.ArrayType, LlvmRuntime.AllocateTexts, $"i32 {requested}, i64 {module.SizeOf(allocate.Element)}, {LlvmRuntime.StringType} {module.StringConstant("")}, ptr {At}")
                        : CallRuntime(LlvmRuntime.ArrayType, LlvmRuntime.AllocateArray, $"i32 {requested}, i64 {module.SizeOf(allocate.Element)}, ptr {At}");

                case MirRvalue.NewArray array:
                    return EmitNewArray(array);

                case MirRvalue.LengthOf length:
                    string measured = Load(length.Place);
                    return Compute($"extractvalue {LlvmRuntime.ArrayType} {measured}, 1");

                case MirRvalue.Borrow borrow:
                    return Lend(borrow.Place, borrow.IsExclusive);

                case MirRvalue.BorrowRange range:
                    return EmitRange(range.Source, range.Start, range.Length);

                case MirRvalue.ConstSlice { Elements.IsEmpty: true }:
                    return "zeroinitializer";

                case MirRvalue.ConstSlice constant:
                    string[] elements = [.. constant.Elements.Select(e => $"{module.StorageTypeName(constant.Element)} {(e is MirOperand.ConstBool { Value: var isTrue } ? (isTrue ? "1" : "0") : Load(e))}")];
                    return module.ConstantElements($"[{elements.Length} x {module.StorageTypeName(constant.Element)}] [{string.Join(", ", elements)}]", elements.Length);

                case MirRvalue.LendNull { IsExclusive: false, Referent.IsText: true }:
                    return "zeroinitializer";

                case MirRvalue.LendNull:
                    module.LendsNull = true;
                    return Module.NullOwner;

                case MirRvalue.Hold hold:
                    return Locate(hold.Place).Address;

                case MirRvalue.Take take:
                    var (source, takenType) = Locate(take.Place);
                    string taken = Compute($"load {module.TypeName(takenType)}, ptr {source}");
                    _text.Append($"  store {module.TypeName(takenType)} zeroinitializer, ptr {source}\n");
                    return taken;

                case MirRvalue.IsNull test:
                    var (tested, testedType) = Locate(test.Place);
                    string owner = Compute($"load {module.TypeName(testedType)}, ptr {tested}");
                    return Compute($"icmp eq ptr {AddressOf(testedType, owner)}, null");

                case MirRvalue.Wrap wrap:
                    return Load(new Place(wrap.Source));

                case MirRvalue.Unwrap unwrap:
                    string unwrapped = Load(new Place(unwrap.Source));
                    RequireObject(TypeOf(unwrap.Source), unwrapped, isAsserted: false);
                    return unwrapped;

                case MirRvalue.IsClass test:
                    return CallRuntime("i1", LlvmRuntime.IsClass, $"ptr {Load(test.Place)}, i32 {Module.NumberOf(test.Class)}");

                case MirRvalue.Upcast upcast:
                    return Load(new Place(upcast.Source));

                case MirRvalue.Downcast downcast:
                    string known = Load(new Place(downcast.Source));
                    RequireClass(known, downcast.Class);
                    return known;

                case MirRvalue.Convert convert:
                    string number = Load(convert.Operand);
                    if (convert.IsChecked)
                    {
                        EmitCheckOfConversion(number, TypeOf(convert.Operand), convert.Type);
                    }

                    return EmitConversion(number, TypeOf(convert.Operand), convert.Type);

                case MirRvalue.SystemCall { Function: MirSystemFunction.LockInput or MirSystemFunction.UnlockInput } call:
                    if (module.Runtime.HasThreads)
                    {
                        CallRuntime(call.Function == MirSystemFunction.LockInput ? LlvmRuntime.LockInput : LlvmRuntime.UnlockInput, "");
                    }

                    return "0";

                case MirRvalue.SystemCall call:
                    return CallRuntime(
                        "i64",
                        call.Function switch
                        {
                            MirSystemFunction.Listen => LlvmRuntime.Listen,
                            MirSystemFunction.LocalPort => LlvmRuntime.LocalPort,
                            MirSystemFunction.Accept => LlvmRuntime.Accept,
                            MirSystemFunction.ArgumentCount => LlvmRuntime.ArgumentCount,
                            MirSystemFunction.ArgumentUnit => LlvmRuntime.ArgumentUnit,
                            MirSystemFunction.VariableUnit => LlvmRuntime.VariableUnit,
                            MirSystemFunction.AreUnitsEqual => LlvmRuntime.AreUnitsEqual,
                            MirSystemFunction.Exit => LlvmRuntime.Exit,
                            MirSystemFunction.TickCount => LlvmRuntime.TickCount,
                            MirSystemFunction.Timestamp => LlvmRuntime.Timestamp,
                            MirSystemFunction.TimestampFrequency => LlvmRuntime.TimestampFrequency,
                            MirSystemFunction.ProcessorCount => LlvmRuntime.ProcessorCount,
                            MirSystemFunction.Connect => LlvmRuntime.Connect,
                            MirSystemFunction.FinishWriting => LlvmRuntime.FinishWriting,
                            _ => throw new InvalidOperationException($"Unknown system function {call.Function}."),
                        },
                        string.Join(", ", call.Arguments.Select(a => $"{module.TypeName(TypeOf(a))} {Load(a)}")));

                case MirRvalue.OpenFile open:
                    return CallRuntime("i64", LlvmRuntime.OpenFile, $"{LlvmRuntime.ArrayType} {Load(open.Path)}, i1 {(open.IsNew ? "true" : "false")}");

                case MirRvalue.Transfer transfer:
                    return EmitTransfer(transfer);

                case MirRvalue.RandomSeed:
                    return CallRuntime("i64", LlvmRuntime.RandomSeed, "");

                case MirRvalue.ReadInput read:
                    return CallRuntime("i32", read.IsPeek ? LlvmRuntime.PeekInput : LlvmRuntime.ReadInput, "");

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

        private string EmitNewArray(MirRvalue.NewArray array)
        {
            string type = module.StorageTypeName(array.Element);
            string[] values = [.. array.Elements.Select(e => ToStorage(array.Element, Load(e)))];
            string created = CallRuntime(LlvmRuntime.ArrayType, LlvmRuntime.AllocateArray, $"i32 {values.Length}, i64 {module.SizeOf(array.Element)}, ptr {At}");
            string elements = Compute($"extractvalue {LlvmRuntime.ArrayType} {created}, 0");
            for (int i = 0; i < values.Length; i++)
            {
                string slot = Compute($"getelementptr {type}, ptr {elements}, i64 {i}");
                _text.Append($"  store {type} {values[i]}, ptr {slot}\n");
            }

            return created;
        }

        private string EmitConstruct(MirRvalue.Construct construct)
        {
            var type = module.Program.Classes[construct.Class.Index];
            string[] values = [.. construct.Fields.Select(Load)];
            string result = type.IsStruct
                ? "zeroinitializer"
                : CallRuntime("ptr", LlvmRuntime.Allocate, $"i64 {module.SizeOf(type.Type)}");
            if (module.HasNumber(type))
            {
                _text.Append($"  store i32 {Module.NumberOf(type.Id)}, ptr {result}\n");
            }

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
                    string address = Compute($"getelementptr {ClassName(type)}, ptr {result}, i32 0, i32 {module.FieldIndex(type, i)}");
                    Store(field, address, values[i]);
                }
            }

            if (type.IsShared)
            {
                string count = Compute($"getelementptr {ClassName(type)}, ptr {result}, i32 0, i32 {module.LockIndex(type)}");
                _text.Append($"  store i64 1, ptr {count}\n");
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

        /// <summary>Ends the program if the number, without its fraction, is not one of the type, or is not a number.</summary>
        private void EmitCheckOfConversion(string value, MirType from, MirType to)
        {
            string name = module.TypeName(from);
            if (from.IsFloating)
            {
                // The limits are exact as a double. A number between the smallest value and the one below loses its fraction and fits.
                // Next to the smallest long there is no such number, and no double for the one below either.
                string wide = from == MirType.Double ? value : Compute($"fpext float {value} to double");
                var (isAbove, least, end) = (to.IsSigned, to.Bits) switch
                {
                    (true, 8) => ("ogt", "-129.0", "128.0"),
                    (true, 16) => ("ogt", "-32769.0", "32768.0"),
                    (true, 32) => ("ogt", "-2147483649.0", "2147483648.0"),
                    (true, _) => ("oge", "-9223372036854775808.0", "9223372036854775808.0"),
                    (false, 8) => ("ogt", "-1.0", "256.0"),
                    (false, 16) => ("ogt", "-1.0", "65536.0"),
                    (false, 32) => ("ogt", "-1.0", "4294967296.0"),
                    _ => ("ogt", "-1.0", "18446744073709551616.0"),
                };
                string above = Compute($"fcmp {isAbove} double {wide}, {least}");
                string below = Compute($"fcmp olt double {wide}, {end}");
                string fits = Compute($"and i1 {above}, {below}");
                CallRuntime(LlvmRuntime.CheckOverflow, $"i1 {Compute($"xor i1 {fits}, true")}, ptr {At}");
                return;
            }

            if (from.IsSigned && (!to.IsSigned || to.Bits < from.Bits))
            {
                long minimum = to.IsSigned ? long.MinValue >> 64 - to.Bits : 0;
                CallRuntime(LlvmRuntime.CheckOverflow, $"i1 {Compute(string.Create(CultureInfo.InvariantCulture, $"icmp slt {name} {value}, {minimum}"))}, ptr {At}");
            }

            int valueBits = to.Bits - (to.IsSigned ? 1 : 0);
            if (valueBits < from.Bits - (from.IsSigned ? 1 : 0))
            {
                long maximum = (1L << valueBits) - 1;
                CallRuntime(LlvmRuntime.CheckOverflow, $"i1 {Compute(string.Create(CultureInfo.InvariantCulture, $"icmp {(from.IsSigned ? "sgt" : "ugt")} {name} {value}, {maximum}"))}, ptr {At}");
            }
        }

        /// <summary>An operation of LLVM that gives the result and whether it does not fit.</summary>
        private string EmitChecked(string operation, MirType type, string left, string right)
        {
            string name = module.TypeName(type);
            string pair = Compute($"call {{ {name}, i1 }} @llvm.{(type.IsSigned ? "s" : "u")}{operation}.with.overflow.{name}({name} {left}, {name} {right})");
            CallRuntime(LlvmRuntime.CheckOverflow, $"i1 {Compute($"extractvalue {{ {name}, i1 }} {pair}, 1")}, ptr {At}");
            return Compute($"extractvalue {{ {name}, i1 }} {pair}, 0");
        }

        private string EmitUnary(MirUnaryOperator @operator, MirType type, string operand)
        {
            string name = module.TypeName(type);
            if (@operator == MirUnaryOperator.NegateChecked)
            {
                return EmitChecked("sub", type, "0", operand);
            }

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
            if (type.IsText)
            {
                string equal = CallRuntime("i1", LlvmRuntime.AreEqual, $"{name} {left}, {name} {right}");
                return @operator == MirBinaryOperator.Equal ? equal : Compute($"xor i1 {equal}, true");
            }

            if (type.IsSharedObject)
            {
                return Compute($"icmp {(@operator == MirBinaryOperator.Equal ? "eq" : "ne")} ptr {left}, {right}"); // The same object, as in C#.
            }

            if (type.IsFloating)
            {
                return Compute($"{FloatingInstruction(@operator)} {name} {left}, {right}");
            }

            if (@operator is MirBinaryOperator.AddChecked or MirBinaryOperator.SubtractChecked or MirBinaryOperator.MultiplyChecked)
            {
                return EmitChecked(@operator == MirBinaryOperator.AddChecked ? "add" : @operator == MirBinaryOperator.SubtractChecked ? "sub" : "mul", type, left, right);
            }

            if (@operator is MirBinaryOperator.Divide or MirBinaryOperator.Remainder)
            {
                if (type.IsSigned)
                {
                    CallRuntime(type.Bits == 32 ? LlvmRuntime.CheckDivision32 : LlvmRuntime.CheckDivision64, $"{name} {left}, {name} {right}, ptr {At}");
                }
                else
                {
                    string isZero = Compute($"icmp eq {name} {right}, 0");
                    CallRuntime(LlvmRuntime.CheckDivisor, $"i1 {isZero}, ptr {At}");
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

        private void EmitTerminator(BlockId block, MirTerminator terminator)
        {
            _span = terminator switch
            {
                MirTerminator.Call c => c.Span,
                MirTerminator.Fail f => f.Span,
                _ => null,
            };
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
                    string invoke = CallOf(callee, arguments);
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

                case MirTerminator.Fail fail:
                    // As in the runtime, the loop does not assume that the function never returns.
                    _text.Append($"  call void {module.Runtime.UseFailure(fail.Reason)}(ptr {At})\n  br label %{block}\n");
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

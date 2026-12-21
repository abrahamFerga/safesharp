using System.Text;

namespace SafeSharp.IntegrationTests;

/// <summary>
/// Generates programs inside the subset that use every type, operator and statement and print what they calculate.
/// Programs end quickly: every loop has a bound that generated code cannot change, and only methods without loops and
/// calls are called inside of loops. Divisions and indexes cannot fail, because a failure would hide the rest of the
/// program. Ownership is not the subject here: owners never move, and nothing uses a variable while it is borrowed.
/// </summary>
internal sealed class ProgramGenerator(int seed)
{
    private const int MaxExpressionDepth = 4;
    private const int MaxIndent = 6;

    /// <summary>The length of every array, and a lower bound for the length of every string. A power of two.</summary>
    private const int Length = 4;

    private static readonly string[] Integers = ["sbyte", "byte", "short", "ushort", "char", "int", "uint", "long", "ulong"];
    private static readonly string[] Numbers = [.. Integers, "float", "double"];

    /// <summary>The types in which C# calculates.</summary>
    private static readonly string[] Wide = ["int", "uint", "long", "ulong", "float", "double"];

    private static readonly Dictionary<string, string[]> Literals = new()
    {
        ["bool"] = ["true", "false"],
        ["char"] = ["'a'", "'Z'", "'0'", "' '", "'\\0'", "'\\n'", "'~'", "'\\uFFFF'"],
        ["sbyte"] = ["(sbyte)0", "(sbyte)1", "(sbyte)-1", "(sbyte)127", "(sbyte)-128", "(sbyte)55"],
        ["byte"] = ["(byte)0", "(byte)1", "(byte)255", "(byte)128", "(byte)77"],
        ["short"] = ["(short)0", "(short)-1", "(short)32767", "(short)-32768", "(short)300"],
        ["ushort"] = ["(ushort)0", "(ushort)1", "(ushort)65535", "(ushort)32768", "(ushort)300"],
        ["int"] = ["0", "1", "-1", "2", "3", "7", "31", "255", "65536", "46341", "2147483647", "-2147483648", "0x7F", "1_000", "0b101"],
        ["uint"] = ["0u", "1u", "2u", "31u", "65536u", "2147483648u", "4294967295u"],
        ["long"] = ["0L", "1L", "-1L", "10L", "4294967296L", "9223372036854775807L", "-9223372036854775808L"],
        ["ulong"] = ["0ul", "1ul", "63ul", "4294967296ul", "9223372036854775808ul", "18446744073709551615ul"],
        ["float"] = ["0f", "1f", "-1.5f", "0.1f", "16777216f", "1e10f", "3.4e38f", "1e-40f"],
        ["double"] = ["0.0", "-0.0", "1.0", "-2.5", "0.1", "1e10", "1e300", "4.9e-324", "9007199254740993.0"],
        ["string"] = ["\"text\"", "\"0123456789\"", "\"tab\\tq\\\"\"", "\"none\"", "\"None\"", "\"a longer {text}\""],
    };

    /// <summary>The types that convert implicitly to a type, except for itself.</summary>
    private static readonly Dictionary<string, string[]> Widening = new()
    {
        ["short"] = ["sbyte", "byte"],
        ["ushort"] = ["byte", "char"],
        ["int"] = ["sbyte", "byte", "short", "ushort", "char"],
        ["uint"] = ["byte", "ushort", "char"],
        ["long"] = ["sbyte", "byte", "short", "ushort", "char", "int", "uint"],
        ["ulong"] = ["byte", "ushort", "char", "uint"],
        ["float"] = ["sbyte", "byte", "short", "ushort", "char", "int", "uint", "long", "ulong"],
        ["double"] = ["sbyte", "byte", "short", "ushort", "char", "int", "uint", "long", "ulong", "float"],
    };

    private const string Helpers = """
        static class Helpers
        {
            public static int Div(int a, int b) => b == 0 || b == -1 ? a : a / b;
            public static int Mod(int a, int b) => b == 0 || b == -1 ? a : a % b;
            public static long Div(long a, long b) => b == 0 || b == -1 ? a : a / b;
            public static long Mod(long a, long b) => b == 0 || b == -1 ? a : a % b;
            public static T Choose<T>(bool first, T a, T b) where T : unmanaged => first ? a : b;
            public static T Exchange<T>(ref T place, T value) where T : unmanaged { T old = place; place = value; return old; }
            public static void Swap<T>(ref T a, ref T b) where T : unmanaged { T t = a; a = b; b = t; }
        }

        sealed class Cell<T> where T : unmanaged
        {
            private T _value;
            public int Writes { get; private set; }
            public Cell(T value) { _value = value; }
            public T Value { get => _value; set { _value = value; Writes++; } }
        }

        """;

    private readonly Random _random = new(seed);
    private readonly StringBuilder _text = new();
    private readonly List<Enumeration> _enums = [];
    private readonly List<Structure> _structs = [];
    private readonly List<Method> _methods = [];
    private readonly List<Variable> _scope = [];
    private int _nextName;
    private int _loopDepth;
    private bool _isInSwitch;

    /// <summary>Whether the current method must not contain loops or calls of other generated methods.</summary>
    private bool _isLeaf;
    private string _returnType = "int";

    private sealed record Enumeration(string Name, string Base, string[] Members);

    private sealed record Structure(string Name, (string Type, string Name)[] Fields, string MixType)
    {
        /// <summary>The operator with this type on the right. The result converts to the type of the left operand.</summary>
        public Operation? FromLeft { get; init; }

        /// <summary>The operator with this type on the left, which returns this type.</summary>
        public Operation? ToSelf { get; init; }
    }

    private sealed record Operation(string Symbol, string Operand, string Result);

    private sealed record Parameter(string Type, string Mode);

    /// <param name="Prefix">The expression before the argument list.</param>
    private sealed record Method(string Prefix, string ReturnType, Parameter[] Parameters, bool IsLeaf);

    /// <param name="Name">An index into an array is written as $.</param>
    /// <param name="Root">The local that must not be used while the variable is borrowed.</param>
    /// <param name="IsPlace">Whether it can be borrowed.</param>
    private sealed record Variable(string Name, string Type, string Root, bool IsAssignable, bool IsPlace = true);

    public string Generate()
    {
        _text.Append("using System;\n\n").Append(Helpers);
        for (int i = 0; i < 2; i++)
        {
            GenerateEnum($"E{i}");
        }

        for (int i = 0; i < 3; i++)
        {
            GenerateStruct($"S{i}");
        }

        GenerateClass();
        GenerateOverloads();
        _text.Append("static class Program\n{\n");
        int count = _random.Next(3, 6);
        for (int i = 0; i < count; i++)
        {
            bool isLeaf = i < 2;
            var parameters = Enumerable.Range(0, _random.Next(1, 4)).Select(_ => new Parameter(AnyType(), Pick("", "", "", "in", "ref", "out"))).ToArray();
            GenerateMethod("static", $"F{i}", AnyType(), parameters, isLeaf);
        }

        GenerateRecursion();
        GenerateMain();
        _text.Append("}\n");
        return _text.ToString();
    }

    private void GenerateEnum(string name)
    {
        string type = Pick("sbyte", "byte", "short", "int", "uint", "long", "ulong");
        string[] members = ["A", "B", "C", "D"];
        _enums.Add(new Enumeration(name, type, members));
        _text.Append($"enum {name} : {type} {{ A, B = {_random.Next(2, 9)}, C, D = {_random.Next(20, 120)} }}\n");
    }

    private void GenerateStruct(string name)
    {
        var fields = Enumerable.Range(0, _random.Next(1, 5)).Select(i => (StructFieldType(), $"M{i}")).ToArray();
        var structure = new Structure(name, fields, AnyScalar());
        string parameters = string.Join(", ", fields.Select((f, i) => $"{f.Item1} p{i}"));
        _text.Append($"struct {name}\n{{\n");
        foreach (var (type, field) in fields)
        {
            Line(1, $"public {type} {field};");
        }

        Line(1, $"public {name}({parameters}) {{ {string.Concat(fields.Select((f, i) => $"{f.Item2} = p{i}; "))}}}");
        GenerateMember(name, $"public {structure.MixType} Mix", structure.MixType, [.. fields.Select(f => (f.Item1, f.Item2))], isReadOnly: false);
        GenerateMember(name, "public readonly int Peek", "int", [.. fields.Select(f => (f.Item1, f.Item2))], isReadOnly: true);

        // Added without operators, because an operator that uses itself may never end.
        _structs.Add(structure);

        // Operators with bool are easily confused with those of C# itself.
        GenerateOperator("bool", "!", (name, "a"));
        GenerateOperator("bool", "==", (name, "a"), ("bool", "b"));
        GenerateOperator("bool", "!=", (name, "a"), ("bool", "b"));
        string left = Pick(Wide);
        var fromLeft = new Operation(Pick("+", "-", "*", "/", "%"), left, Pick([left, .. Widening[left]]));
        GenerateOperator(fromLeft.Result, fromLeft.Symbol, (left, "a"), (name, "b"));
        var toSelf = new Operation(Pick("+", "-", "&", "|", "^"), AnyScalar(), name);
        GenerateOperator(name, toSelf.Symbol, (name, "a"), (toSelf.Operand, "b"));
        _text.Append("}\n\n");
        _structs[^1] = structure with { FromLeft = fromLeft, ToSelf = toSelf };
    }

    private void GenerateOperator(string result, string symbol, params (string Type, string Name)[] operands)
    {
        _scope.Clear();
        foreach (var (type, name) in operands)
        {
            AddVariable(name, type, name, isAssignable: true);
        }

        Line(1, $"public static {result} operator {symbol}({string.Join(", ", operands.Select(o => $"{o.Type} {o.Name}"))})");
        GenerateBody(result, isLeaf: true, statements: _random.Next(2));
    }

    /// <summary>Methods that differ only by types that have the same representation.</summary>
    private void GenerateOverloads()
    {
        _text.Append("static class Kinds\n{\n");
        string[] types = [.. _enums.Select(e => e.Name), .. Integers];
        for (int i = 0; i < types.Length; i++)
        {
            Line(1, $"public static int Of(in {types[i]}[] a) => a.Length + {i * 10};");
            Line(1, $"public static int Of({types[i]} a) => {i * 10 + 1};");
        }

        _text.Append("}\n\n");
    }

    /// <summary>One class with a field of every kind.</summary>
    private void GenerateClass()
    {
        string a = AnyType(), b = AnyScalar(), element = AnyValue(), property = AnyScalar();
        _class = [(a, "A"), (b, "B"), ("S2", "S"), (property, "P"), ("string", "T"), ($"{element}[]", "Items")];
        _text.Append("sealed class C\n{\n");
        Line(1, $"public {a} A = {Literal(a)};");
        Line(1, $"public {b} B;");
        Line(1, "public S2 S;");
        Line(1, $"private {property} _p = {Literal(property)};");
        Line(1, $"public {element}[] Items = new {element}[{Length}];");
        Line(1, "public int Sets { get; private set; }");
        Line(1, "public string T { get; set; }");
        Line(1, $"public {property} P {{ get => _p; set {{ _p = value; Sets++; }} }}");
        Line(1, "public C(string text) { T = text; }");
        GenerateMember("C", "public int Step", "int", _class, isReadOnly: false);
        _text.Append("}\n\n");
    }

    private (string Type, string Name)[] _class = [];

    private void GenerateMember(string owner, string signature, string returnType, (string Type, string Name)[] fields, bool isReadOnly)
    {
        _scope.Clear();
        foreach (var (type, field) in fields)
        {
            AddVariable(field, type, "this", isAssignable: !isReadOnly, isPlace: field != "P" && field != "T");
        }

        string parameter = AnyScalar();
        AddVariable("x", parameter, "x", isAssignable: true);
        Line(1, $"{signature}({parameter} x)");
        GenerateBody(returnType, isLeaf: true, statements: _random.Next(1, 4));
        if (owner == "C")
        {
            _step = parameter;
        }
        else
        {
            _members[$"{owner}.{signature[(signature.LastIndexOf(' ') + 1)..]}"] = (returnType, parameter);
        }
    }

    private readonly Dictionary<string, (string ReturnType, string Parameter)> _members = [];
    private string _step = "int";

    private void GenerateMethod(string modifiers, string name, string returnType, Parameter[] parameters, bool isLeaf)
    {
        _scope.Clear();
        for (int i = 0; i < parameters.Length; i++)
        {
            AddVariable($"p{i}", parameters[i].Type, $"p{i}", isAssignable: parameters[i].Mode != "in");
        }

        string list = string.Join(", ", parameters.Select((p, i) => $"{(p.Mode.Length == 0 ? "" : p.Mode + " ")}{p.Type} p{i}"));
        Line(1, $"{modifiers} {returnType} {name}({list})");
        string[] outs = [.. parameters.Select((p, i) => p.Mode == "out" ? $"p{i} = {Literal(p.Type)};" : "").Where(s => s.Length > 0)];
        GenerateBody(returnType, isLeaf, _random.Next(3, 8), outs);
        _methods.Add(new Method($"Program.{name}", returnType, parameters, isLeaf));
    }

    /// <summary>A method that calls itself with a smaller first argument.</summary>
    private void GenerateRecursion()
    {
        string type = AnyType();
        _scope.Clear();
        AddVariable("n", "int", "n", isAssignable: false);
        AddVariable("x", type, "x", isAssignable: true);
        Line(1, $"static {type} Recursive(int n, {type} x)");
        _methods.Add(new Method("Program.Recursive", type, [], IsLeaf: false));
        _recursive = type;
        GenerateBody(type, isLeaf: true, statements: 2, "if (n <= 0 || n > 5) return x;", $"x = Program.Recursive(n - 1, {Expression(type, 2)});");
        _methods.RemoveAt(_methods.Count - 1);
    }

    private string _recursive = "int";

    private void GenerateBody(string returnType, bool isLeaf, int statements, params string[] first)
    {
        _isLeaf = isLeaf;
        _returnType = returnType;
        Line(1, "{");
        foreach (string line in first)
        {
            Line(2, line);
        }

        Statements(2, statements);
        Line(2, $"return {Expression(returnType, 0)};");
        Line(1, "}");
        _text.Append('\n');
    }

    /// <summary>
    /// The program's work is in Run, which can also return early. Main writes all 32 bits of its result, because a Linux
    /// exit status has only 8 (ADR-0015).
    /// </summary>
    private void GenerateMain()
    {
        _scope.Clear();
        _isLeaf = false;
        _returnType = "int";
        Line(1, "static int Run()");
        Line(1, "{");
        Line(2, "int h = 17;");
        Line(2, "var o = new C(\"object\");");
        Line(2, "var cell = new Cell<S1>(default);");
        AddVariable("h", "int", "h", isAssignable: true);
        foreach (var (type, field) in _class)
        {
            AddVariable($"o.{field}", type, "o", isAssignable: true, isPlace: field != "P" && field != "T");
        }

        AddVariable("cell.Value", "S1", "cell", isAssignable: true, isPlace: false);
        foreach (string type in _random.GetItems(Numbers, 4))
        {
            Declare(type, 2, Literal(type));
        }

        for (int i = 0; i < 2; i++)
        {
            foreach (var method in _methods.ToArray())
            {
                string name = $"r{_nextName++}";
                Line(2, $"{method.ReturnType} {name} = {CallOf(method, 2)};");
                AddVariable(name, method.ReturnType, name, isAssignable: true);
            }

            Line(2, $"h = h * 31 + o.Step({Expression(_step, 1)});");
            Line(2, $"var q{i} = Program.Recursive({_random.Next(6)}, {Expression(_recursive, 2)});");
            AddVariable($"q{i}", _recursive, $"q{i}", isAssignable: true);
            Statements(2, 3);
        }

        // Everything that is left in variables.
        foreach (var variable in _scope.Where(v => IsPrintable(v.Type) || Numbers.Contains(v.Type) || IsEnum(v.Type)).ToArray())
        {
            Print(2, Use(variable), variable.Type);
        }

        Line(2, "Console.WriteLine($\"{cell.Writes} {o.Sets}\");");
        Line(2, "return h;");
        Line(1, "}");
        _text.Append('\n');
        Line(1, "static int Main()");
        Line(1, "{");
        Line(2, "int result = Run();");
        Line(2, "Console.WriteLine(result);");
        Line(2, "return result & 127;");
        Line(1, "}");
    }

    private void Statements(int indent, int count)
    {
        for (int i = 0; i < count; i++)
        {
            Statement(indent);
        }
    }

    private void Block(int indent, int count, string? last = null)
    {
        int scope = _scope.Count;
        Line(indent, "{");
        Statements(indent + 1, count);
        if (last is not null)
        {
            Line(indent + 1, last);
        }

        Line(indent, "}");
        _scope.RemoveRange(scope, _scope.Count - scope);
    }

    private void Statement(int indent)
    {
        bool canNest = indent < MaxIndent;
        bool canLoop = canNest && !_isLeaf && _loopDepth < 2;
        switch (_random.Next(16))
        {
            case 0 or 1:
                string declared = AnyType();
                Declare(declared, indent, Expression(declared, 1));
                break;

            case 2 when !_isLeaf:
                string element = AnyValue();
                string array = $"a{_nextName++}";
                Line(indent, _random.Next(2) == 0
                    ? $"var {array} = new {element}[{Length}];"
                    : $"{element}[] {array} = {{ {string.Join(", ", Enumerable.Range(0, Length).Select(_ => Expression(element, 2)))} }};");
                AddVariable(array, element + "[]", array, isAssignable: true);
                break;

            case 3 or 4 when canNest:
                Line(indent, $"if ({Expression("bool", 1)})");
                Block(indent, _random.Next(1, 4), last: _random.Next(5) == 0 ? Jump() : null);
                if (_random.Next(2) == 0)
                {
                    Line(indent, "else");
                    Block(indent, _random.Next(1, 3));
                }

                break;

            case 5 or 6 when canLoop:
                Loop(indent);
                break;

            case 7 when canNest:
                Switch(indent);
                break;

            case 8 when canNest:
                BorrowingBlock(indent);
                break;

            case 9:
                string printed = Pick("bool", "char", "string", "int", "long", Pick(Integers), Pick(Numbers));
                Print(indent, printed is "float" or "double" ? NonConstant(printed, 1) : Expression(printed, 1), printed);
                break;

            case 10:
                string swapped = AnyValue();
                if (PickVariable(v => v.Type == swapped && v is { IsAssignable: true, IsPlace: true }) is { } a
                    && PickVariable(v => v.Type == swapped && v is { IsAssignable: true, IsPlace: true } && v.Root != a.Root) is { } b)
                {
                    // The index of the second must not change the first.
                    string second = Use(b, readOnlyIndex: true);
                    Line(indent, $"Helpers.Swap(ref {Use(a, readOnlyIndex: true)}, ref {second});");
                }

                break;

            case 11 when Call(AnyType(), 0) is { } call && !call.StartsWith('('): // Not a value in place of a call.
                Line(indent, $"{call};");
                break;

            default:
                string type = AnyType();
                if (PickVariable(v => v.Type == type && v.IsAssignable) is { } target)
                {
                    Line(indent, $"{Assignment(target, 0)};");
                }

                break;
        }
    }

    private string Jump() => _random.Next(3) switch
    {
        0 when _loopDepth > 0 => "continue;",
        1 when _loopDepth > 0 || _isInSwitch => "break;",
        _ => $"return {Expression(_returnType, 2)};",
    };

    private void Loop(int indent)
    {
        string counter = $"i{_nextName++}";
        int bound = _random.Next(1, 7);
        bool wasInSwitch = _isInSwitch;
        _isInSwitch = false;
        _loopDepth++; // The condition also runs once per iteration.
        int scope = _scope.Count;
        if (_random.Next(4) == 0 && PickVariable(v => v.Name.EndsWith("[$]", StringComparison.Ordinal) && !v.Name.Contains('.')) is { } elements)
        {
            string item = $"x{_nextName++}";
            Line(indent, $"foreach ({(_random.Next(2) == 0 ? "var" : elements.Type)} {item} in {elements.Root})");
            WithoutRoot(elements.Root, () =>
            {
                AddVariable(item, elements.Type, item, isAssignable: false, isPlace: false);
                Block(indent, _random.Next(1, 4));
            });
        }
        else
        {
            AddVariable(counter, "int", counter, isAssignable: false);
            string condition = _random.Next(2) == 0 ? "" : $" && {Expression("bool", 2)}";
            switch (_random.Next(3))
            {
                case 0:
                    Line(indent, $"for (int {counter} = 0; {counter} < {bound}{condition}; {counter}++)");
                    Block(indent, _random.Next(1, 4), last: _random.Next(5) == 0 ? "continue;" : null);
                    break;
                case 1:
                    Line(indent, $"int {counter} = 0;");
                    Line(indent, $"while ({counter}++ < {bound}{condition})");
                    Block(indent, _random.Next(1, 4));
                    break;
                default:
                    Line(indent, $"int {counter} = 0;");
                    Line(indent, "do");
                    Block(indent, _random.Next(1, 4));
                    Line(indent, $"while (++{counter} < {bound}{condition});");
                    break;
            }
        }

        _scope.RemoveRange(scope, _scope.Count - scope);
        _loopDepth--;
        _isInSwitch = wasInSwitch;
    }

    private void Switch(int indent)
    {
        string type = Pick("int", "char", "byte", "long", "string", "bool", _enums[0].Name, _enums[1].Name);
        string[] labels = [.. Literals.GetValueOrDefault(type, [.. Enum(type).Select(m => $"{type}.{m}")]).OrderBy(_ => _random.Next()).Take(3)];
        bool wasInSwitch = _isInSwitch;
        Line(indent, $"switch ({NonConstant(type, 1)})");
        Line(indent, "{");
        _isInSwitch = true;
        int position = _random.Next(labels.Length + 1);
        for (int i = 0; i <= labels.Length; i++)
        {
            if (i == position)
            {
                Line(indent + 1, "default:");
                Section();
            }

            if (i < labels.Length)
            {
                Line(indent + 1, $"case {labels[i]}:");
                if (i == labels.Length - 1 || _random.Next(4) != 0)
                {
                    Section();
                }
                else if (i + 1 == position)
                {
                    Section();
                }
            }
        }

        _isInSwitch = wasInSwitch;
        Line(indent, "}");

        void Section()
        {
            int scope = _scope.Count;
            Statements(indent + 2, _random.Next(1, 3));
            Line(indent + 2, _random.Next(4) == 0 ? Jump() : "break;");
            _scope.RemoveRange(scope, _scope.Count - scope);
        }
    }

    /// <summary>A block with a reference. The variable behind it is not usable until the end of the block.</summary>
    private void BorrowingBlock(int indent)
    {
        string type = AnyType();
        bool isExclusive = _random.Next(3) > 0;
        if (PickVariable(v => v.Type == type && v.IsPlace && (v.IsAssignable || !isExclusive)) is not { } target)
        {
            return;
        }

        string name = $"r{_nextName++}";
        Line(indent, "{");
        Line(indent + 1, $"ref {(isExclusive ? "" : "readonly ")}{type} {name} = ref {Use(target)};");
        WithoutRoot(target.Root, () =>
        {
            AddVariable(name, type, name, isExclusive);
            Statements(indent + 1, _random.Next(1, 4));
        });
        Line(indent, "}");
    }

    private void WithoutRoot(string root, Action generate)
    {
        var outer = _scope.ToArray();
        _scope.RemoveAll(v => v.Root == root);
        generate();
        _scope.Clear();
        _scope.AddRange(outer);
    }

    private void Declare(string type, int indent, string initializer)
    {
        string name = $"v{_nextName++}";
        Line(indent, $"{(_random.Next(3) == 0 ? "var" : type)} {name} = {initializer};");
        AddVariable(name, type, name, isAssignable: true);
    }

    /// <summary>Adds a variable and everything in it.</summary>
    private void AddVariable(string name, string type, string root, bool isAssignable, bool isPlace = true)
    {
        if (type.EndsWith("[]", StringComparison.Ordinal))
        {
            AddVariable(name + "[$]", type[..^2], root, isAssignable);
            return;
        }

        _scope.Add(new Variable(name, type, root, isAssignable, isPlace));
        if (_structs.Find(s => s.Name == type) is { } structure)
        {
            // A part of a property is a part of a copy, which C# does not let anyone assign.
            foreach (var field in structure.Fields)
            {
                AddVariable($"{name}.{field.Name}", field.Type, root, isAssignable && isPlace, isPlace);
            }
        }
    }

    private string Use(Variable variable, bool readOnlyIndex = false)
    {
        string index = readOnlyIndex ? $"{_random.Next(Length)}" : $"({Expression("int", 3)} & {Length - 1})";
        return variable.Name.Replace("$", index, StringComparison.Ordinal);
    }

    private Variable? PickVariable(Func<Variable, bool> condition)
    {
        var candidates = _scope.Where(condition).ToArray();
        return candidates.Length == 0 ? null : candidates[_random.Next(candidates.Length)];
    }

    /// <summary>An assignment in any form, without parentheses.</summary>
    private string Assignment(Variable target, int depth)
    {
        string type = target.Type;
        string place = Use(target);
        bool isNumber = Numbers.Contains(type);
        bool isInteger = Integers.Contains(type);
        return _random.Next(6) switch
        {
            0 when isNumber => Pick($"{place}++", $"{place}--", $"++{place}", $"--{place}"),
            1 when isNumber => $"{place} {Pick("+=", "-=", "*=")} {Expression(type, depth + 1)}",
            1 when _structs.Find(s => s.Name == type)?.ToSelf is { } own => $"{place} {own.Symbol}= {Expression(own.Operand, depth + 1)}",
            2 when isInteger => $"{place} {Pick("<<=", ">>=", ">>>=")} {Expression("int", depth + 1)}",
            4 when isNumber && PickOperator(o => CanConvert(type, o.Operand) && CanConvert(o.Result, type)) is { } structure =>
                $"{place} {structure.FromLeft!.Symbol}= {Expression(structure.Name, depth + 1)}",
            3 when isInteger || type == "bool" || IsEnum(type) => $"{place} {Pick("&=", "|=", "^=")} {Expression(type, depth + 1)}",
            _ => $"{place} = {Expression(type, depth + 1)}",
        };
    }

    private static bool CanConvert(string from, string to) => from == to || (Widening.TryGetValue(to, out var narrower) && narrower.Contains(from));

    private Structure? PickOperator(Func<Operation, bool> condition)
    {
        var candidates = _structs.Where(s => s.FromLeft is { } operation && condition(operation)).ToArray();
        return candidates.Length == 0 ? null : candidates[_random.Next(candidates.Length)];
    }

    /// <summary>
    /// Compound expressions are parenthesized, which also avoids the generic-call ambiguity of <c>F(a &lt; b, c &gt; (d))</c>.
    /// </summary>
    private string Expression(string type, int depth)
    {
        if (_random.Next(6) == 0)
        {
            return Literal(type);
        }

        if (_random.Next(6) == 0 && Widening.TryGetValue(type, out var narrower))
        {
            return $"({type})({NonConstant(Pick(narrower), depth + 1)})"; // Implicit conversions are in the operators.
        }

        return NonConstant(type, depth);
    }

    /// <summary>
    /// C# rejects constant expressions that overflow. An expression is only constant if all of its operands are, so every
    /// operator has one that is not.
    /// </summary>
    private string NonConstant(string type, int depth)
    {
        if (depth >= MaxExpressionDepth || _random.Next(4) == 0)
        {
            return Leaf(type);
        }

        switch (_random.Next(12))
        {
            case 0:
                return $"({NonConstant("bool", depth + 1)} ? {Expression(type, depth + 1)} : {Expression(type, depth + 1)})";
            case 1 when type != "string":
                return $"Helpers.Choose<{type}>({Expression("bool", depth + 1)}, {Expression(type, depth + 1)}, {Expression(type, depth + 1)})";
            case 2 when PickVariable(v => v.Type == type && v.IsAssignable) is { } target:
                return $"({Assignment(target, depth)})";
            case 3 when type != "string" && PickVariable(v => v.Type == type && v is { IsAssignable: true, IsPlace: true }) is { } exchanged:
                string place = Use(exchanged, readOnlyIndex: true);
                string value = "";
                WithoutRoot(exchanged.Root, () => value = Expression(type, depth + 1));
                return $"Helpers.Exchange(ref {place}, {value})";
            case 4 or 5 when Call(type, depth) is { } call:
                return call;
        }

        return type switch
        {
            "bool" => BoolExpression(depth),
            "string" => Leaf(type),
            _ when _structs.Find(s => s.Name == type) is { } structure => structure.ToSelf is { } own && _random.Next(3) == 0
                ? $"({NonConstant(type, depth + 1)} {own.Symbol} {Expression(own.Operand, depth + 1)})"
                : Creation(structure, depth),
            _ when IsEnum(type) => EnumExpression(type, depth),
            _ => NumberExpression(type, depth),
        };
    }

    private string Leaf(string type)
    {
        if (PickVariable(v => v.Type == type) is { } variable)
        {
            // Not an unlimited index expression, because leaves end the recursion.
            string index = PickVariable(v => v.Type == "int" && !v.Name.Contains('$')) is { } i ? $"({i.Name} & {Length - 1})" : "1";
            return variable.Name.Replace("$", index, StringComparison.Ordinal);
        }

        return Opaque(type);
    }

    /// <summary>A value that is not a constant expression, for types without a variable in scope.</summary>
    private string Opaque(string type) => type == "string"
        ? $"(Helpers.Choose<bool>(true, {Literal("bool")}, true) ? {Literal(type)} : {Literal(type)})"
        : $"Helpers.Choose<{type}>({Literal("bool")}, {Literal(type)}, {Literal(type)})";

    private string NumberExpression(string type, int depth)
    {
        if (!Wide.Contains(type))
        {
            // C# calculates in a wider type, and only a cast gets back.
            return $"({type})({NonConstant(Pick([.. Numbers, .. _enums.Select(e => e.Name)]), depth + 1)})";
        }

        bool isInteger = Integers.Contains(type);
        string other = _random.Next(3) == 0 ? Pick(Widening[type]) : type;
        string left = NonConstant(type, depth + 1);
        string right = Expression(other, depth + 1);
        if (_random.Next(2) == 0)
        {
            (left, right) = (right, left);
        }

        switch (_random.Next(14))
        {
            case 12 when PickOperator(o => o.Result == type) is { } structure:
                return $"({Expression(structure.FromLeft!.Operand, depth + 1)} {structure.FromLeft.Symbol} {NonConstant(structure.Name, depth + 1)})";
            case 13 when type == "int" && PickVariable(v => v.Name.EndsWith("[$]", StringComparison.Ordinal) && (IsEnum(v.Type) || Integers.Contains(v.Type))) is { } items:
                return _random.Next(2) == 0 ? $"Kinds.Of(in {items.Name[..^3]})" : $"Kinds.Of({Use(items)})";
            case 0 when type is not ("uint" or "ulong"):
                return $"(-{NonConstant(type, depth + 1)})";
            case 1 when isInteger:
                return $"(~{NonConstant(type, depth + 1)})";
            case 2 or 3 when isInteger:
                return $"({left} {Pick("&", "|", "^")} {right})";
            case 4 when isInteger:
                return $"({NonConstant(type, depth + 1)} {Pick("<<", ">>", ">>>")} {Expression("int", depth + 1)})";
            case 5 when type is "int" or "long":
                return $"Helpers.{Pick("Div", "Mod")}({NonConstant(type, depth + 1)}, {Expression(type, depth + 1)})";
            case 5 when isInteger:
                return $"({NonConstant(type, depth + 1)} {Pick("/", "%")} ({NonConstant(type, depth + 1)} | 1u))";
            case 5:
                return $"({left} {Pick("/", "%")} {right})";
            case 6 when isInteger:
                return $"({NonConstant(type, depth + 1)} {Pick("/", "%")} {Pick("3", "7", "10", "16", "1000")}{(type is "int" or "long" ? "" : "u")})";
            case 7 when type == "double":
                return $"Math.Sqrt({NonConstant(type, depth + 1)})";
            case 7 when type == "int":
                string text = Leaf("string");
                return _random.Next(2) == 0 ? $"{text}.Length" : $"(int){text}[({Expression("int", depth + 1)} & {Length - 1})]";
            case 8 or 9:
                return $"({type})({NonConstant(Pick([.. Numbers.Where(t => t != type), .. _enums.Select(e => e.Name)]), depth + 1)})";
            default:
                return $"({left} {Pick("+", "-", "*")} {right})";
        }
    }

    private string EnumExpression(string type, int depth) => _random.Next(3) switch
    {
        0 => $"({type})({NonConstant(Pick(Numbers), depth + 1)})",
        1 => $"(~{NonConstant(type, depth + 1)})",
        _ => $"({NonConstant(type, depth + 1)} {Pick("&", "|", "^")} {Expression(type, depth + 1)})",
    };

    private string BoolExpression(int depth)
    {
        switch (_random.Next(10))
        {
            case 8 or 9 when PickOperator(_ => true) is { } structure:
                string operand = NonConstant(structure.Name, depth + 1);
                return _random.Next(3) == 0 ? $"(!{operand})" : $"({operand} {Pick("==", "!=")} {Expression("bool", depth + 1)})";
            case 0:
                return $"(!{NonConstant("bool", depth + 1)})";
            case 1 or 2:
                return $"({NonConstant("bool", depth + 1)} {Pick("&&", "||", "&", "|", "^", "==", "!=")} {Expression("bool", depth + 1)})";
            case 3:
                return $"({Leaf("string")} {Pick("==", "!=")} {Expression("string", depth + 1)})";
            default:
                string type = Pick([.. Numbers, .. _enums.Select(e => e.Name)]);
                string other = !IsEnum(type) && _random.Next(3) == 0 && Widening.TryGetValue(type, out var narrower) ? Pick(narrower) : type;
                return $"({NonConstant(type, depth + 1)} {Pick("<", "<=", ">", ">=", "==", "!=")} {Expression(other, depth + 1)})";
        }
    }

    private string Creation(Structure structure, int depth) => _random.Next(2) == 0
        ? $"new {structure.Name}({string.Join(", ", structure.Fields.Select(f => Expression(f.Type, depth + 1)))})"
        : $"new {structure.Name} {{ {string.Join(", ", structure.Fields.Where(_ => _random.Next(3) > 0).Select(f => $"{f.Name} = {Expression(f.Type, depth + 1)}"))} }}";

    private string? Call(string returnType, int depth)
    {
        if (_random.Next(2) == 0)
        {
            // A method of a struct that is in a variable.
            var candidates = _members.Where(m => m.Value.ReturnType == returnType).Select(m => m.Key.Split('.')).ToArray();
            if (candidates.Length > 0
                && candidates[_random.Next(candidates.Length)] is [var type, var name]
                && PickVariable(v => v.Type == type) is { } receiver)
            {
                return $"{Use(receiver)}.{name}({Expression(_members[$"{type}.{name}"].Parameter, depth + 1)})";
            }
        }

        var methods = _methods.Where(m => m.ReturnType == returnType && m.Prefix != "Program.Recursive" && (_loopDepth == 0 || m.IsLeaf)).ToArray();
        return _isLeaf || methods.Length == 0 ? null : CallOf(methods[_random.Next(methods.Length)], depth);
    }

    /// <summary>The arguments after and before a borrowed variable do not use it.</summary>
    private string CallOf(Method method, int depth)
    {
        var outer = _scope.ToArray();
        var borrowed = new string?[method.Parameters.Length];
        for (int i = 0; i < borrowed.Length; i++)
        {
            var (type, mode) = method.Parameters[i];
            if (mode.Length > 0)
            {
                var target = PickVariable(v => v.Type == type && v.IsPlace && (v.IsAssignable || mode == "in"));
                borrowed[i] = target is not null ? $"{mode} {Use(target, readOnlyIndex: true)}" : mode == "out" ? "out _" : "";
                _scope.RemoveAll(v => v.Root == target?.Root);
            }
        }

        string[] arguments = [.. method.Parameters.Select((p, i) => borrowed[i] ?? Expression(p.Type, depth + 1))];
        _scope.Clear();
        _scope.AddRange(outer);
        return arguments.Contains("") ? Opaque(method.ReturnType) : $"{method.Prefix}({string.Join(", ", arguments)})";
    }

    private void Print(int indent, string expression, string type)
    {
        string printed = IsPrintable(type) ? expression
            : type is "float" or "double" ? $"(long)({expression} * 1000)"
            : type == "char" ? $"(int)({expression})"
            : $"(long)({expression})";
        Line(indent, _random.Next(2) == 0 ? $"Console.WriteLine({printed});" : $"Console.Write($\"{{{printed}}};\");");
    }

    /// <summary>Other values have no text that is the same in every culture and encoding.</summary>
    private static bool IsPrintable(string type) => type is "bool" or "string" || (Integers.Contains(type) && type != "char");

    private bool IsEnum(string type) => _enums.Exists(e => e.Name == type);

    private string[] Enum(string type) => _enums.Find(e => e.Name == type)?.Members ?? [];

    private string Literal(string type) => Literals.TryGetValue(type, out var literals) ? Pick(literals)
        : IsEnum(type) ? $"{type}.{Pick(Enum(type))}"
        : $"default({type})";

    private string AnyScalar() => Pick("bool", "int", Pick(Numbers), Pick(Numbers), _enums[_random.Next(_enums.Count)].Name);

    /// <summary>A type that can be in structs and arrays.</summary>
    private string AnyValue() => _structs.Count > 0 && _random.Next(4) == 0 ? _structs[_random.Next(_structs.Count)].Name : AnyScalar();

    private string StructFieldType() => AnyValue();

    private string AnyType() => _random.Next(10) == 0 ? "string" : AnyValue();

    private string Pick(params string[] choices) => choices[_random.Next(choices.Length)];

    private void Line(int indent, string line) => _text.Append(' ', indent * 4).Append(line).Append('\n');
}

using System.Globalization;
using System.Text;

namespace SafeSharp.IntegrationTests;

/// <summary>
/// Random programs with unions whose cases are classes, structs with objects, and values, see ADR-0030, section 8. The unions move between
/// locals, fields, parameters and results, and patterns look at them, change the objects in them and take cases out of them.
/// The generator decides for each variable of a pattern whether it lends or owns, and only writes uses that fit: a union whose case is lent
/// changes only after the last use of the variable, and a union whose case was taken on some path is only used again after an assignment.
/// So every program is valid.
/// </summary>
/// <param name="clearsMovedPlaces">
/// Whether each move, also the one by a pattern that owns, writes the default value into its place, as the native program does. On .NET
/// the output must be the same as without it. If it is not, the program uses something that it has moved, and the generator is wrong.
/// </param>
/// <param name="forgetsPattern">
/// Whether the generator forgets what one pattern in <c>Main</c> does with its union. The program then uses the union as if the variable
/// were a copy, as it is in C#. So it need not be valid.
/// </param>
internal sealed class MovedUnionProgramGenerator(int seed, bool clearsMovedPlaces = false, bool forgetsPattern = false)
{
    private const int Unions = 3;

    /// <summary>The variable that every round and call changes.</summary>
    private const string Count = "n";

    private const string Prelude = """
        using System;
        using System.Collections.Generic;

        struct Num
        {
            public int A;
            public int Number;
            public Num(int a) { A = a; Number = a + 1; }
            public int Sum() => A * 3 + Number;
            public void Bump() { A++; }
            public readonly void Show() { Console.Write($"#{A},{Number} "); }
        }

        struct Text
        {
            public string? Name;
            public int Number;
            public Text(int number) { Name = "t" + number % 10; Number = number; }
            public int Sum() => Number + (Name == null ? 0 : Name.Length);
            public void Bump() { Number++; Name += "."; }
            public readonly void Show() { Console.Write($"'{Name}',{Number} "); }
        }

        sealed class Node
        {
            public int Value;
            public U0 Next;
            public Node(int value, U0 next) { Value = value; Next = next; }
            public int Sum() => Value + Next.Sum();
            public void Raise(int n) { Value += n; }
            public void Show() { Console.Write($"({Value} "); Next.Show(); Console.Write(") "); }
        }

        sealed class Leaf
        {
            public int Value;
            public int[]? Items;
            public Leaf(int value) { Value = value; Items = new int[value & 3]; }
            public int Sum() => Value + (Items == null || Items.Length == 0 ? 0 : Items[0]);
            public void Raise(int n) { Value += n; if (Items != null && Items.Length > 0) { Items[0] += n; } }
            public void Show() { Console.Write($"<{Value} {(Items == null ? -1 : Items.Length)}> "); }
        }


        """;

    private readonly Random _random = new(seed);
    private readonly StringBuilder _code = new();
    private readonly StringBuilder _types = new(Prelude);
    private readonly (string Type, string Name)[][] _fields = new (string, string)[2][];
    private readonly string[][] _cases = new string[Unions][];
    private readonly List<Method> _methods = [];

    /// <summary>The places that can be changed here, and unless they are in <see cref="_fixed"/>, moved.</summary>
    private readonly List<(string Type, string Path)> _variables = [];
    private readonly List<(string Type, string Path)> _readOnly = [];

    /// <summary>What the variables of patterns lend.</summary>
    private readonly List<(string Path, bool IsExclusive)> _loans = [];

    /// <summary>Variables of patterns through which objects change. Moving a part of one would make it own.</summary>
    private readonly List<(string Type, string Name)> _fixed = [];

    /// <summary>Variables of patterns that must own the case, so something has to change or move each of them.</summary>
    private readonly List<(string Type, string Name)> _owning = [];

    /// <summary>What was moved on some path to this point. A place in here is no part of another one in here.</summary>
    private HashSet<string> _moved = [];
    private readonly Dictionary<string, string> _typeOf = [];

    /// <summary>What the arguments of the current call lend until it returns.</summary>
    private readonly List<string> _lent = [];

    /// <summary>Places that must have a value when the method returns.</summary>
    private List<string> _references = [];
    private string? _result;
    private bool _isMain;

    /// <summary>Whether what the next pattern does with its union is not noted.</summary>
    private bool _forgets;
    private bool _isStep;
    private int _indent;
    private int _names;

    private sealed record Method(string Name, string Result, (string Modifier, string Type)[] Parameters);

    private sealed record LoopScope(HashSet<string> Before, HashSet<string> AtBreak, bool CanBreak = true);

    private enum Use
    {
        /// <summary>The variable is a value of its own, and the union keeps the case.</summary>
        Copy,
        Look,
        ChangeObjects,
        Own,
    }

    public string Generate()
    {
        _fields[0] = [.. Shuffle([("Node?", "A"), ("int", "Number"), .. Some(("Leaf?", "B"), ("List<int>?", "C"), ("string?", "D"))])];
        _fields[1] = [.. Shuffle([(Pick("Node?", "Leaf?"), "A"), ("int", "Number"), .. Some(("P0", "In"), ("Node?", "B"), ("string?", "D"))])];
        _cases[0] = [.. Shuffle(["Node", Pick("Num", "int"), .. Some("Leaf", "P0", "P1", "Text", "bool")])];
        for (int i = 1; i < Unions; i++)
        {
            _cases[i] = [.. Shuffle([Pick("Node", "P0", "P1", "Leaf"), .. Some("Node", "Leaf", "P0", "P1", "Text", "Num", "int", "bool")]).Distinct()];
            if (_cases[i].Length == 1)
            {
                _cases[i] = [.. _cases[i], "Num"];
            }
        }

        DeclareStruct(0);
        DeclareStruct(1);
        for (int i = 0; i < Unions; i++)
        {
            DeclareUnion(i);
        }

        DeclareShelf();
        for (int i = 0; i < 6; i++)
        {
            WriteMethod(i);
        }

        WriteMain();
        var program = new StringBuilder().Append(_types).Append("static class Program\n{\n");
        WriteHelpers(program);
        return program.Append(_code).Append("}\n").ToString();
    }

    // --- Declarations ---
    private void DeclareStruct(int index)
    {
        string name = "P" + index;
        var fields = _fields[index];
        string sum = string.Concat(fields.Select(f => $" + {Number(f.Type, f.Name)}"));
        string shown = string.Concat(fields.Select(f => ShowText(f.Type, f.Name) + " "));
        string first = fields.First(f => f.Name == "A").Type;
        _types.Append($"struct {name}\n{{\n");
        foreach (var (type, field) in fields)
        {
            _types.Append($"    public {type} {field};\n");
        }

        // The constructor leaves the other fields out.
        _types.Append($"    public {name}({first} a, int number) {{ A = a; Number = number; }}\n");
        _types.Append($"    public {Pick("readonly ", "")}int Sum() => 0{sum};\n");
        _types.Append($"    public {Pick("readonly ", "")}void Show() {{ Console.Write(\"[\"); {shown}Console.Write(\"] \"); }}\n");
        _types.Append($"    public {Pick("readonly ", "")}{first} Lent() => A;\n");
        _types.Append("    public void Bump() { Number++; }\n    public void Twice() { Bump(); this.Bump(); }\n    public void Drop() { A = null; }\n");
        string raised = string.Concat(fields.Select(f => f.Type switch
        {
            "Node?" or "Leaf?" => $"if ({f.Name} != null) {{ {f.Name}.Raise(n); }} ",
            "P0" => $"{f.Name}.Touch(n); ",
            _ => "",
        }));

        // Changes only objects, so a pattern whose variable calls it can lend.
        _types.Append($"    public void Touch(int n) {{ {raised}}}\n}}\n\n");
    }

    private void DeclareUnion(int index)
    {
        string name = "U" + index;
        string[] cases = _cases[index];
        string terminal = cases.FirstOrDefault(c => !IsMoved(c)) is { } value ? $"({name}){NewValue(value, "n")}" : $"Program.Make{name}(n)";
        _types.Append($"union {name}({string.Join(", ", cases)})\n{{\n");
        _types.Append($"    public {Pick("readonly ", "")}int Sum() => this switch {{ {string.Concat(cases.Select((c, i) => $"{c} c{i} => {Number(c, "c" + i)} * 3 + {i}, "))}}};\n");
        _types.Append($"    public {Pick("readonly ", "")}void Show()\n    {{\n        switch (this)\n        {{\n");
        _types.Append(string.Concat(cases.Select((c, i) => $"            case {c} c{i}: {ShowText(c, "c" + i)} break;\n")));
        _types.Append("        }\n    }\n\n");
        _types.Append($"    public void Raise(int n)\n    {{\n{string.Concat(cases.Select((c, i) => ObjectChange(c, "c" + i, "n") is { } change ? $"        if (this is {c} c{i}) {{ {change} }}\n" : ""))}    }}\n\n");
        _types.Append($"    public void Reset(int n) {{ this = Program.Make{name}(n); }}\n");
        var objects = cases.Where(c => c == "Node" || (IsStruct(c) && FieldsOf(c).Contains(("Node?", "A")))).ToArray();
        if (objects.Length > 0)
        {
            _types.Append($"    public {Pick("readonly ", "")}Node? Lent()\n    {{\n{string.Concat(objects.Select((c, i) => $"        if (this is {c} c{i}) {{ return c{i}{(c == "Node" ? "" : Pick(".A", ".Lent()"))}; }}\n"))}        return null;\n    }}\n\n");
            _types.Append($"    public Node? Pull(int n)\n    {{\n{string.Concat(objects.Select((c, i) => $"        if (this is {c} c{i}) {{ this = {terminal}; return c{i}{(c == "Node" ? "" : ".A")}; }}\n"))}        return null;\n    }}\n\n");
        }

        Member("Step", () =>
        {
            _variables.Add((name, "this"));
            _references = ["this"];
        });
        _types.Append("}\n\n");
    }

    private void DeclareShelf()
    {
        _types.Append("sealed class Shelf\n{\n");
        for (int i = 0; i < Unions; i++)
        {
            _types.Append($"    public U{i} Field{i};\n    public U{i} Property{i} {{ get; set; }}\n    private readonly U{i} _fixed{i};\n");
        }

        // No field has an initializer, so the constructor assigns each on every path.
        _types.Append($"    public Shelf({string.Concat(Enumerable.Range(0, Unions).Select(i => $"U{i} u{i}, "))}int n)\n    {{\n");
        for (int i = 0; i < Unions; i++)
        {
            _types.Append($"        if (n % {i + 2} == 0) {{ Field{i} = u{i}; Property{i} = Program.MakeU{i}(n); }} else {{ Field{i} = Program.MakeU{i}(n + 1); Property{i} = u{i}; }}\n");
            _types.Append($"        _fixed{i} = Program.MakeU{i}(n + 2);\n        Field{i}.Raise(n);\n");
        }

        _types.Append($"    }}\n\n    public int Fixed() => {string.Join(" + ", Enumerable.Range(0, Unions).Select(i => $"_fixed{i}.Sum()"))};\n");
        for (int i = 0; i < Unions; i++)
        {
            _types.Append($"    public U{i} Exchange{i}(U{i} u) {{ var old = Field{i}; Field{i} = u; return old; }}\n");
        }

        Member("Step", () =>
        {
            for (int i = 0; i < Unions; i++)
            {
                _variables.Add(("U" + i, "Field" + i));
                _readOnly.Add(("U" + i, "Property" + i));
                _readOnly.Add(("U" + i, "_fixed" + i));
                _references.Add("Field" + i);
            }
        });
        _types.Append("}\n\n");
    }

    /// <summary>A method with random statements. It only calls methods that call nothing random, so no two can call each other without end.</summary>
    private void Member(string name, Action declare)
    {
        int start = _code.Length;
        _indent = 1;
        Line($"public void {name}(int n)");
        Line("{");
        _indent = 2;
        _isStep = true;
        _result = "void";
        declare();
        Block(_random.Next(2, 5), 2, null);
        Restore([]);
        _isStep = false;
        _indent = 1;
        Line("}");
        _types.Append(_code.ToString(start, _code.Length - start));
        _code.Length = start;
        Reset();
    }

    private void WriteHelpers(StringBuilder program)
    {
        program.Append("    public static Node MakeNode(int n) => new Node(n, MakeU0(n / 2));\n");
        program.Append("    public static int UseNode(Node? node) => node == null ? -1 : node.Sum();\n    public static int UseLeaf(Leaf? leaf) => leaf == null ? -2 : leaf.Sum();\n");
        for (int i = 0; i < 2; i++)
        {
            string made = string.Join(", ", _fields[i].Select(f => f.Name + " = " + f.Type switch
            {
                "Node?" => "n % 3 == 0 ? null : MakeNode(n / 2)",
                "Leaf?" => "n % 4 == 1 ? null : new Leaf(n)",
                "List<int>?" => "new List<int> { n, n + 1 }",
                "string?" => "n % 5 == 0 ? null : \"s\" + n % 100",
                "int" => "n",
                _ => "MakeP0(n + 1)",
            }));
            program.Append($"    public static P{i} MakeP{i}(int n) => new P{i} {{ {made} }};\n    public static int UseP{i}(P{i} p) => p.Sum();\n");
            program.Append($"    public static void ChangeP{i}(ref P{i} p, int n) {{ if (n % 5 == 0) {{ p = MakeP{i}(n); }} else {{ p.Twice(); p.Touch(n); }} }}\n");
        }

        for (int i = 0; i < Unions; i++)
        {
            string name = "U" + i;
            string[] cases = [.. _cases[i].OrderBy(IsMoved)];
            program.Append($"    public static {name} Make{name}(int n)\n    {{\n        if (n <= 0) {{ return {NewValue(cases[0], IsMoved(cases[0]) ? "0" : "n")}; }}\n        switch (n % {cases.Length})\n        {{\n");
            for (int c = 1; c < cases.Length; c++)
            {
                program.Append($"            case {c}: return {NewValue(cases[c], "n")};\n");
            }

            program.Append($"            default: return new {name}({NewValue(cases[0], "n")});\n        }}\n    }}\n\n");
            program.Append($"    public static int Use{name}({name} u) => u.Sum();\n    public static int Look{name}(in {name} u) => u.Sum();\n    public static {name} Same{name}({name} u) => u;\n");
            program.Append($"    public static void Change{name}(ref {name} u, int n) {{ if (n % 4 == 0) {{ u = Make{name}(n); }} else if (n % 4 == 1) {{ u.Reset(n); }} else {{ u.Raise(n); }} }}\n");
            program.Append($"    public static bool TryMake{name}(int n, out {name} u) {{ u = Make{name}(n); return n % 3 == 0; }}\n");
            program.Append($"    public static void Exchange{name}(ref {name} a, ref {name} b) {{ {name} c = a; a = b; b = c; }}\n\n");
        }

        if (clearsMovedPlaces)
        {
            program.Append("    public static T Moved<T>(ref T place) { T value = place; place = default!; return value; }\n\n");
        }
    }

    private void WriteMethod(int index)
    {
        string result = _random.Next(3) == 0 ? "Node?" : "U" + _random.Next(Unions);
        var parameters = Enumerable.Range(0, _random.Next(1, 4))
            .Select(_ => _random.Next(4) == 0 ? ("", Pick("Node?", "P0", "P1")) : (Pick("", "", "ref ", "in ", "out "), "U" + _random.Next(Unions))).ToArray();
        _code.Append($"    static {result} M{index}({string.Concat(parameters.Select((p, i) => $"{p.Item1}{p.Item2} p{i}, "))}int n)\n    {{\n");
        _indent = 2;
        for (int i = 0; i < parameters.Length; i++)
        {
            var (modifier, type) = parameters[i];
            (modifier == "in " ? _readOnly : _variables).Add((type, "p" + i));
            if (modifier is "ref " or "out ")
            {
                _references.Add("p" + i);
            }

            if (modifier == "out ")
            {
                Line($"p{i} = {New(type)};");
            }
        }

        _result = result;
        Block(_random.Next(3, 7), 3, null, Return);
        _code.Append("    }\n\n");
        Reset();
        _methods.Add(new Method("M" + index, result, parameters));
    }

    private void WriteMain()
    {
        _code.Append("    static int Main()\n    {\n        int n = 1;\n");
        _indent = 2;
        Line($"var shelf = new Shelf({string.Concat(Enumerable.Range(0, Unions).Select(i => $"MakeU{i}({i + 3}), "))}{_random.Next(1, 9)});");
        for (int i = 0; i < Unions; i++)
        {
            _variables.Add(("U" + i, "shelf.Field" + i));
            _readOnly.Add(("U" + i, "shelf.Property" + i));
        }

        for (int i = 0; i < Unions; i++)
        {
            Declare("U" + i);
        }

        _isMain = true;
        Block(forgetsPattern ? 10 : 26, 3, null, () =>
        {
            if (forgetsPattern)
            {
                ForgottenPattern();
            }

            foreach (var (type, path) in _variables.Where(v => (IsMoved(v.Type) || IsMoved(v.Type.TrimEnd('?'))) && CanRead(v.Path)).ToArray())
            {
                Line($"Console.Write(\"{path} \"); {ShowText(type, path)} Console.WriteLine();");
            }

            _moved.RemoveWhere(m => !IsPart(m, "shelf"));
            Restore([]);
        });
        _isMain = false;
        Line("Console.WriteLine($\"{n % 1000} {shelf.Fixed()}\");");
        _code.Append("        return 0;\n    }\n");
        Reset();
    }

    private void Reset()
    {
        _variables.Clear();
        _readOnly.Clear();
        _loans.Clear();
        _fixed.Clear();
        _owning.Clear();
        _moved.Clear();
        _references = [];
        _result = null;
    }

    // --- Statements ---

    /// <summary>Statements with their own scope.</summary>
    /// <param name="last">Writes the end of the block, where its variables are still there.</param>
    private void Block(int count, int depth, LoopScope? loop, Action? last = null)
    {
        int variables = _variables.Count, readOnly = _readOnly.Count, loans = _loans.Count, fixedVariables = _fixed.Count, owning = _owning.Count;
        for (int i = 0; i < count; i++)
        {
            Statement(depth, loop);
        }

        Trigger(owning);
        last?.Invoke();
        CloseScope(variables, readOnly, loans, fixedVariables, owning);
    }

    private void CloseScope(int variables, int readOnly, int loans, int fixedVariables, int owning)
    {
        foreach (var (_, path) in _variables.Skip(variables))
        {
            _moved.RemoveWhere(m => IsPart(m, path));
        }

        Truncate(_variables, variables);
        Truncate(_readOnly, readOnly);
        Truncate(_loans, loans);
        Truncate(_fixed, fixedVariables);
        Truncate(_owning, owning);

        static void Truncate<T>(List<T> list, int count) => list.RemoveRange(count, list.Count - count);
    }

    /// <summary>Changes or moves each variable that must own its case. If one is gone, something already did.</summary>
    private void Trigger(int start)
    {
        foreach (var (type, name) in _owning.Skip(start).ToArray())
        {
            if (!CanMove(name))
            {
                continue;
            }

            if (IsStruct(type) && _random.Next(4) > 0)
            {
                Line(Pick($"{name}.Bump();", $"{name}.Twice();", $"{name}.Number = {Number()};", $"{name}.Drop();", $"{name}.Number++;", $"{name} = {New(type)};"));
            }
            else if (_random.Next(4) == 0)
            {
                Line($"{name} = {New(type)};");
            }
            else
            {
                Line($"{Count} += Program.Use{type}({Moving(name)});");
                Move(type, name);
            }
        }
    }

    private void Statement(int depth, LoopScope? loop)
    {
        switch (_random.Next(depth > 0 ? 34 : 18))
        {
            case 0:
                Declare(Pick("Node?", "U0", "U1", "U2", "P0", "P1"));
                break;
            case 1 or 2 or 3:
                Assign();
                break;
            case 4:
                UseByValue();
                break;
            case 5 or 6:
                CallMethod();
                break;
            case 7 or 8:
                ChangeUnion();
                break;
            case 9:
                ReadSomething();
                break;
            case 10:
                if (FindPlace(t => IsUnion(t) || IsStruct(t) || t is "Node" or "Leaf", CanRead, isRead: true) is { } shown)
                {
                    Line($"{ShowText(shown.Type, shown.Path)} Console.WriteLine();");
                }

                break;
            case 11:
                TwoPlaces();
                break;
            case 12:
                UseNullable();
                break;
            case 13:
                UsePatternVariable();
                break;
            case 14:
                UseShelf();
                break;
            case 15 or 16:
                PatternInExpression();
                break;
            case 17:
                ThroughReference();
                break;
            case 18 or 19:
                Branch(depth, loop);
                break;
            case 20:
                Loop(depth);
                break;
            case 21 or 22 or 23 or 24 or 25 or 26:
                IfPattern(depth, loop);
                break;
            case 27 or 28:
                IfNotPattern(depth, loop);
                break;
            case 29:
                PatternOfValue(depth, loop);
                break;
            case 30 or 31:
                WhilePattern(depth);
                break;
            default:
                Switch(depth, loop);
                break;
        }
    }

    private void Declare(string type)
    {
        string name = NewName();
        Line($"{type} {name} = {Value(type)};");
        _variables.Add((type, name));
    }

    private void Assign()
    {
        var before = _moved.ToHashSet();
        string type = Pick("U0", "U1", "U2", "U0", "U1", "U2", "Node?", "P0", "P1", "Node", "Leaf", "int");
        string value = type == "int" ? Number() : Value(type);

        // The value can have moved the target or its parts, but nothing around it.
        var targets = Places(_variables).Where(p => p.Type == type && p.Path != Count && !_moved.Any(m => m != p.Path && IsPart(p.Path, m)) && !_loans.Any(l => Overlap(l.Path, p.Path))).ToArray();
        var wanted = targets.Where(p => _moved.Any(m => IsPart(m, p.Path))).ToArray();
        if (targets.Length == 0)
        {
            _moved = before;
            return;
        }

        var target = Pick(wanted.Length > 0 && _random.Next(2) == 0 ? wanted : targets);
        if (type == "int" && !CanChange(target.Path))
        {
            return;
        }

        Line($"{target.Path} = {value};");
        _moved.RemoveWhere(m => IsPart(m, target.Path));
    }

    private void UseByValue()
    {
        string type = Pick("U0", "U1", "U2", "Node?", "Leaf?", "P0", "P1");
        Line($"{Count} += Program.Use{type.TrimEnd('?')}({Value(type)});");
    }

    private void CallMethod()
    {
        if (_methods.Count == 0 || _isStep)
        {
            return;
        }

        var before = _moved.ToHashSet();
        var method = Pick(_methods.ToArray());
        if (Call(method) is not { } call)
        {
            _moved = before;
            return;
        }

        if (_random.Next(3) == 0)
        {
            Line($"{call};");
            return;
        }

        string name = NewName();
        Line($"{method.Result} {name} = {call};");
        _variables.Add((method.Result, name));
    }

    /// <summary>A call whose arguments do not touch what earlier arguments lend. Null if a place for one is missing.</summary>
    private string? Call(Method method)
    {
        var arguments = new List<string>();
        foreach (var (modifier, type) in method.Parameters)
        {
            if (modifier == "")
            {
                arguments.Add(Value(type));
                continue;
            }

            // An out argument is a whole variable.
            var place = modifier == "in " ? FindPlace(t => t == type, CanRead, isRead: true, isReferable: true)
                : FindPlace(t => t == type, p => CanChange(p) && (modifier == "ref " || p[0] == 'v' && !p.Contains('.', StringComparison.Ordinal)), isReferable: true);
            if (place is not { } found)
            {
                _lent.Clear();
                return null;
            }

            arguments.Add(modifier + found.Path);
            _lent.Add(found.Path);
        }

        _lent.Clear();
        return $"{method.Name}({string.Concat(arguments.Select(a => a + ", "))}{Number()})";
    }

    private void ChangeUnion()
    {
        if (FindPlace(IsUnion, CanChange) is not { } place)
        {
            return;
        }

        switch (_random.Next(6))
        {
            case 0:
                Line($"{place.Path}.Raise({Number()});");
                break;
            case 1:
                Line($"{place.Path}.Reset({Number()});");
                break;
            case 2 when !_isStep:
                Line($"{place.Path}.Step({Number()});");
                break;
            case 3 when HasNode(place.Type):
                string name = NewName();
                Line($"Node? {name} = {place.Path}.Pull({Number()});");
                _variables.Add(("Node?", name));
                break;
            case 4 when HasNode(place.Type):
                Line($"if ({place.Path}.Lent() != null) {{ {place.Path}.Lent()!.Value += {Number()}; }}");
                break;
            case 5 when place.Path != "this":
                Line($"if (Program.TryMake{place.Type}({Number()}, out {place.Path})) {{ {Count}++; }}");
                break;
            default:
                if (place.Path != "this")
                {
                    Line($"Program.Change{place.Type}(ref {place.Path}, {Number()});");
                }

                break;
        }
    }

    private void ReadSomething()
    {
        if (FindPlace(t => t != "string?" && t != "List<int>?", CanRead, isRead: true) is not { } place)
        {
            return;
        }

        if (HasNode(place.Type) && _random.Next(3) == 0)
        {
            string name = NewName();
            Line($"{{ var {name} = {place.Path}.Lent(); if ({name} != null) {{ {Count} += {name}.Value; }} }}");
        }
        else if (IsUnion(place.Type) && _random.Next(2) == 0)
        {
            Line($"{Count} += {Test(place)} ? {Number()} : {Number()};");
        }
        else
        {
            Line($"{Count} += {Number(place.Type, place.Path)};");
        }
    }

    /// <summary>A test alone, which reads only the tag.</summary>
    private string Test((string Type, string Path) place)
    {
        string first = Pick(CasesOf(place.Type)), second = Pick(CasesOf(place.Type));
        return first == second || _random.Next(2) == 0
            ? $"{place.Path} is {Pick("", "not ")}{first}"
            : $"{place.Path} is {first} or {second}";
    }

    private void TwoPlaces()
    {
        if (FindPlace(IsUnion, CanChange, isReferable: true) is not { } first)
        {
            return;
        }

        _lent.Add(first.Path);
        if (FindPlace(t => t == first.Type, CanChange, isReferable: true) is { } second)
        {
            Line($"Program.Exchange{first.Type}(ref {first.Path}, ref {second.Path});");
        }

        _lent.Clear();
    }

    /// <summary>An object that can be null goes into a union, or a union into it.</summary>
    private void UseNullable()
    {
        if (FindPlace(t => t == "Node?", CanMove) is { } node)
        {
            _lent.Add(node.Path);
            if (_random.Next(2) == 0)
            {
                // The union is only moved on one of the two paths.
                string value = Value("U0");
                Line($"if ({node.Path} != null) {{ {node.Path}.Next = {value}; }}");
                _lent.Clear();
                return;
            }

            if (FindPlace(HasNodeCase, CanChange) is { } union)
            {
                Line($"if ({node.Path} != null) {{ {union.Path} = {Moving(node.Path)}; }}");
                Move(node.Type, node.Path);
            }

            _lent.Clear();
        }
    }

    /// <summary>What only the variable of a pattern that changes the objects of its case can do.</summary>
    private void UsePatternVariable()
    {
        var variables = _fixed.Where(f => CanRead(f.Name) && !_loans.Any(l => IsPart(l.Path, f.Name))).ToArray();
        if (variables.Length == 0)
        {
            return;
        }

        var (type, name) = Pick(variables);
        if (IsStruct(type) && _random.Next(2) == 0)
        {
            string first = FieldsOf(type).First(f => f.Name == "A").Type;
            Line($"if ({name}.A != null) {{ {name}.A.{(first == "Node?" && _random.Next(2) == 0 ? $"Next = {Value("U0")}" : $"Raise({Number()})")}; }}");
            return;
        }

        Line(ObjectChange(type, name, Number())!);
    }

    private void UseShelf()
    {
        if (!_isMain)
        {
            return;
        }

        int i = _random.Next(Unions);
        string property = "shelf.Property" + i;
        if (_random.Next(2) == 0 && !_loans.Any(l => Overlap(l.Path, property)))
        {
            Line($"{property} = {Value("U" + i)};");
        }
        else if (CanChange("shelf"))
        {
            if (_random.Next(2) == 0)
            {
                Line($"shelf.Step({Number()});");
                return;
            }

            // The method needs the whole shelf, so nothing in it can move into the argument.
            string name = NewName();
            _lent.Add("shelf");
            Line($"var {name} = shelf.Exchange{i}({Value("U" + i)});");
            _lent.Clear();
            _variables.Add(("U" + i, name));
        }
    }

    private void ThroughReference()
    {
        if (FindPlace(IsUnion, CanChange, isReferable: true) is not { } place)
        {
            return;
        }

        string name = NewName("r");
        Line($"{{ ref {place.Type} {name} = ref {place.Path}; {Pick($"{name}.Raise({Number()});", $"{name}.Reset({Number()});", $"{name} = {New(place.Type)};")} {Count} += {name}.Sum(); }}");
        if (CasesOf(place.Type).FirstOrDefault(c => IsMoved(c)) is { } type)
        {
            name = NewName("r");
            string variable = NewName();
            Line($"{{ ref {place.Type} {name} = ref {place.Path}; if ({name} is {type} {variable}) {{ {ObjectChange(type, variable, Number())} }} {Count} += Program.Look{place.Type}(in {name}); }}");
        }
    }

    // --- Patterns ---

    /// <summary>A union to test, with one of its cases, and what the variable of the pattern does with it. Null if there is no such union.</summary>
    private (string Union, string Path, string Case, Use Use)? FindTested()
    {
        if (FindPlace(IsUnion, CanRead, isRead: true) is not { } place)
        {
            return null;
        }

        string type = Pick(CasesOf(place.Type));
        return (place.Type, place.Path, type, UseOf(place.Path, type));
    }

    private Use UseOf(string path, string type)
    {
        if (!IsMoved(type))
        {
            return Use.Copy;
        }

        bool isVariable = Places(_variables).Any(v => v.Path == path);
        return _random.Next(10) switch
        {
            < 5 when isVariable && CanMove(path) => Use.Own,
            < 8 when isVariable && CanChange(path) => Use.ChangeObjects,
            _ => Use.Look,
        };
    }

    /// <summary>Starts the scope of the variable of a pattern at the place where it matched.</summary>
    private void Open(string type, string name, string? tested, Use use)
    {
        switch (use)
        {
            case Use.Copy:
                _variables.Add((type, name));
                break;
            case Use.Look:
                _readOnly.Add((type, name));
                Lend(tested!, false);
                break;
            case Use.ChangeObjects:
                _readOnly.Add((type, name));
                Lend(tested!, true);
                _fixed.Add((type, name));
                if (type == "Node")
                {
                    _variables.Add(("U0", name + ".Next"));
                    _variables.Add(("int", name + ".Value"));
                }

                break;
            default:
                _variables.Add((type, name));
                _owning.Add((type, name));
                break;
        }
    }

    private void Lend(string tested, bool isExclusive)
    {
        if (!_forgets)
        {
            _loans.Add((tested, isExclusive));
        }
    }

    /// <summary>The pattern has taken the union on some path to here.</summary>
    private void TakeTested(string union, string path)
    {
        if (!_forgets)
        {
            Move(union, path);
        }

        if (clearsMovedPlaces)
        {
            Line($"{path} = default;");
        }
    }

    private void IfPattern(int depth, LoopScope? loop)
    {
        if (FindTested() is not { } tested)
        {
            return;
        }

        string name = NewName();
        string condition = $"{tested.Path} is {tested.Case} {name}";
        bool isNarrowed = _random.Next(3) == 0;
        if (isNarrowed)
        {
            condition = (_random.Next(3) == 0 ? $"({condition} ? true : false)" : condition) + $" && {Number(tested.Case, name)} % 2 == 0";
        }

        // A second pattern in the same condition can only look, so that both can stay lent.
        (string, string, string, Use)? second = null;
        string secondName = NewName();
        if (tested.Use is Use.Look or Use.Copy && _random.Next(3) == 0 && FindTested() is { Use: Use.Look or Use.Copy } other)
        {
            condition += $" && {other.Path} is {other.Case} {secondName}";
            second = other;
        }

        Line($"if ({condition})");
        var before = _moved.ToHashSet();
        bool leaves = Body(_random.Next(1, 5), depth - 1, loop, () =>
        {
            if (tested.Use == Use.Own)
            {
                TakeTested(tested.Union, tested.Path);
            }

            Open(tested.Case, name, tested.Path, tested.Use);
            if (second is { } s)
            {
                Open(s.Item3, secondName, s.Item2, s.Item4);
            }
        });
        var first = leaves ? [] : _moved;
        _moved = before.ToHashSet();
        bool isTaken = tested.Use == Use.Own && isNarrowed;
        if (_random.Next(2) == 0)
        {
            Line("else");
            Body(_random.Next(isTaken ? 0 : 1, 4), depth - 1, loop, () =>
            {
                if (isTaken)
                {
                    TakeTested(tested.Union, tested.Path);
                }
            }, canLeave: false);
        }
        else if (isTaken)
        {
            Move(tested.Union, tested.Path);
            if (clearsMovedPlaces)
            {
                Line($"else {{ {tested.Path} = default; }}");
            }
        }

        Join(first);
    }

    /// <summary>A pattern that matches, and whose union is used afterwards although the variable can own the case.</summary>
    private void ForgottenPattern()
    {
        if (FindPlace(t => IsUnion(t) && CasesOf(t).Any(c => c != "Leaf" && IsMoved(c)), CanChange) is not { } place)
        {
            return;
        }

        string type = Pick(CasesOf(place.Type).Where(c => c != "Leaf" && IsMoved(c)).ToArray()), name = NewName();
        var use = UseOf(place.Path, type);
        Line($"{place.Path} = new {place.Type}({New(type)});");
        Line($"if ({place.Path} is {type} {name})");
        Body(_random.Next(0, 3), 1, null, () =>
        {
            _forgets = true;
            if (use == Use.Own)
            {
                TakeTested(place.Type, place.Path);
            }

            Open(type, name, place.Path, use);
            _forgets = false;
        });

        // Here one sees a change that should have stayed in the variable.
        Line($"{place.Path}.Show(); Console.WriteLine();");
        Block(2, 1, null);
    }

    /// <summary>The variable is there after the statement, because the other path leaves or gives it a value.</summary>
    private void IfNotPattern(int depth, LoopScope? loop)
    {
        if (FindTested() is not { } tested)
        {
            return;
        }

        string name = NewName();
        bool assigns = tested.Use is Use.Own or Use.Copy && _random.Next(2) == 0;
        if (!assigns && loop == null && _result == null)
        {
            return;
        }

        Line($"if ({tested.Path} is not {tested.Case} {name})");
        var before = _moved.ToHashSet();
        if (assigns)
        {
            Line($"{{ {name} = {New(tested.Case)}; }}");
            if (clearsMovedPlaces && tested.Use == Use.Own)
            {
                Line($"{tested.Path} = default;");
            }
        }
        else
        {
            // An assignment here stands between the pattern and the uses of the variable, which is enough to make it own.
            Line("{");
            _indent++;
            _loans.Add((tested.Path, false));
            Block(_random.Next(0, 3), 0, null, () => Leave(loop));
            _loans.RemoveAt(_loans.Count - 1);
            _indent--;
            Line("}");
            _moved = before;
            if (tested.Use == Use.Own && clearsMovedPlaces)
            {
                Line($"{tested.Path} = default;");
            }
        }

        // From here to the end of the scope around it, or for a while.
        if (tested.Use == Use.Own)
        {
            Move(tested.Union, tested.Path);
        }

        int variables = _variables.Count, readOnly = _readOnly.Count, loans = _loans.Count, fixedVariables = _fixed.Count, owning = _owning.Count;
        Open(tested.Case, name, tested.Path, tested.Use);
        if (tested.Use is Use.Look or Use.ChangeObjects && _random.Next(2) == 0)
        {
            // After the last use of the variable, the union can change again.
            int count = _random.Next(1, 4);
            for (int i = 0; i < count; i++)
            {
                SimpleStatement();
            }

            CloseScope(variables, readOnly, loans, fixedVariables, owning);
        }
    }

    /// <summary>A statement that declares nothing for the statements after it.</summary>
    private void SimpleStatement()
    {
        switch (_random.Next(4))
        {
            case 0:
                Assign();
                break;
            case 1:
                ReadSomething();
                break;
            default:
                UsePatternVariable();
                break;
        }
    }

    /// <summary>The tested value has no name, so the variable owns its case whatever happens to it.</summary>
    private void PatternOfValue(int depth, LoopScope? loop)
    {
        string union = "U" + _random.Next(Unions);
        string type = Pick(CasesOf(union)), name = NewName();
        string value = Value(union);
        Line($"if (({value}) is {type} {name})");
        var before = _moved.ToHashSet();
        bool leaves = Body(_random.Next(1, 4), depth - 1, loop, () => _variables.Add((type, name)));
        var first = leaves ? [] : _moved;
        _moved = before;
        Join(first);
    }

    private void PatternInExpression()
    {
        if (FindTested() is not { } tested)
        {
            return;
        }

        string name = NewName();
        if (tested.Use != Use.Own)
        {
            Line($"{Count} += {tested.Path} is {tested.Case} {name}{Pick("", $" && {Number(tested.Case, name)} > 9")} ? {Number()} : {Number()};");
            name = NewName();
            Line($"{Count} += {tested.Path} is {tested.Case} {name} ? {Number(tested.Case, name)} : {tested.Path}.Sum();");
            return;
        }

        Line($"{Count} += {tested.Path} is {tested.Case} {name} ? Program.Use{tested.Case}({name}) : {Number()};");
        TakeTested(tested.Union, tested.Path);
    }

    /// <summary>In each round, the variable gets the case that the round before has put into the union.</summary>
    private void WhilePattern(int depth)
    {
        if (FindTested() is not { } tested)
        {
            return;
        }

        string name = NewName(), round = NewName("i");
        Line($"int {round} = 0;");
        Line($"while ({round}++ < {_random.Next(2, 5)} && {tested.Path} is {tested.Case} {name})");
        var before = _moved.ToHashSet();
        var atBreak = new HashSet<string>();
        bool leaves = Body(_random.Next(1, 5), depth - 1, new LoopScope(before, atBreak), () =>
        {
            if (tested.Use == Use.Own)
            {
                TakeTested(tested.Union, tested.Path);
            }

            Open(tested.Case, name, tested.Path, tested.Use);
        }, canLeave: false, () =>
        {
            // The next node of a chain takes the place of this one.
            if (tested is { Use: Use.Own, Case: "Node", Union: "U0" } && _moved.Contains(tested.Path) && CanMove(name + ".Next"))
            {
                Line($"{tested.Path} = {Moving(name + ".Next")};");
                Move("U0", name + ".Next");
                _moved.Remove(tested.Path);
            }

            Restore(before);
        });
        _ = leaves;
        EndLoop(before, atBreak);
    }

    private void Switch(int depth, LoopScope? loop)
    {
        if (FindPlace(IsUnion, CanRead, isRead: true) is not { } place)
        {
            return;
        }

        Line($"switch ({place.Path})");
        Line("{");
        _indent++;
        var before = _moved.ToHashSet();
        HashSet<string>? after = null;
        var cases = Shuffle(CasesOf(place.Type)).Take(_random.Next(1, 5)).ToArray();
        foreach (string type in cases)
        {
            string name = NewName();
            bool isTest = _random.Next(4) == 0;
            var use = UseOf(place.Path, type);
            Line($"case {type}{(isTest ? "" : " " + name)}:");
            Section(() =>
            {
                if (isTest)
                {
                    return;
                }

                if (use == Use.Own)
                {
                    TakeTested(place.Type, place.Path);
                }

                Open(type, name, place.Path, use);
            });
        }

        if (_random.Next(2) == 0)
        {
            Line("default:");
            Section(() => { });
        }
        else if (cases.Length < CasesOf(place.Type).Length || after == null)
        {
            _moved = before.ToHashSet();
            Join(after ?? []);
            after = _moved;
        }

        _indent--;
        Line("}");
        _moved = after ?? before;

        void Section(Action open)
        {
            _moved = before.ToHashSet();
            bool leaves = Body(_random.Next(1, 4), depth - 1, loop is null ? null : loop with { CanBreak = false }, open);
            _indent++;
            if (!leaves)
            {
                Line("break;");
                Join(after ?? []);
                after = _moved;
            }

            _indent--;
        }
    }

    // --- Control flow ---

    /// <summary>A block in braces. The result says whether it always leaves the method or the round.</summary>
    private bool Body(int count, int depth, LoopScope? loop, Action open, bool canLeave = true, Action? last = null)
    {
        Line("{");
        _indent++;
        int variables = _variables.Count, readOnly = _readOnly.Count, loans = _loans.Count, fixedVariables = _fixed.Count, owning = _owning.Count;
        open();
        bool leaves = canLeave && (loop != null || _result != null) && _random.Next(4) == 0;
        for (int i = 0; i < count; i++)
        {
            Statement(depth, loop);
        }

        Trigger(owning);
        last?.Invoke();
        if (leaves)
        {
            Leave(loop);
        }

        CloseScope(variables, readOnly, loans, fixedVariables, owning);
        _indent--;
        Line("}");
        return leaves;
    }

    private void Leave(LoopScope? loop)
    {
        if (loop == null || (_result != null && _random.Next(3) == 0))
        {
            Return();
        }
        else if (loop.CanBreak && _random.Next(2) == 0)
        {
            loop.AtBreak.UnionWith(_moved);
            Line("break;");
        }
        else
        {
            Restore(loop.Before);
            Line("continue;");
        }
    }

    private void Branch(int depth, LoopScope? loop)
    {
        string condition = _random.Next(3) == 0 && FindPlace(IsUnion, CanRead, isRead: true) is { } tested ? Test(tested) : Condition();
        Line($"if ({condition})");
        var before = _moved.ToHashSet();
        bool leaves = Body(_random.Next(1, 4), depth - 1, loop, () => { });
        var first = leaves ? [] : _moved;
        _moved = before;
        if (_random.Next(2) == 0)
        {
            Line("else");
            Body(_random.Next(1, 4), depth - 1, loop, () => { }, canLeave: false);
        }

        Join(first);
    }

    private void Loop(int depth)
    {
        string name = NewName("i");
        Line($"for (int {name} = 0; {name} < {_random.Next(1, 4)}; {name}++)");
        var before = _moved.ToHashSet();
        var atBreak = new HashSet<string>();
        Body(_random.Next(2, 6), depth - 1, new LoopScope(before, atBreak), () => { }, canLeave: false, () => Restore(before));
        EndLoop(before, atBreak);
    }

    private void EndLoop(HashSet<string> before, HashSet<string> atBreak)
    {
        _moved = before.ToHashSet();

        // Variables of the loop are gone.
        atBreak.RemoveWhere(m => !_variables.Any(v => IsPart(m, v.Path)));
        Join(atBreak);
    }

    /// <summary>Gives everything a new value that was moved and is not in the given set.</summary>
    private void Restore(HashSet<string> allowed)
    {
        foreach (string path in _moved.Where(m => !allowed.Any(a => IsPart(m, a))).Order(StringComparer.Ordinal).ToArray())
        {
            Line($"{path} = {New(_typeOf[path])};");
            _moved.Remove(path);
        }
    }

    private void Return()
    {
        var saved = _moved.ToHashSet();
        string value = _result == "void" ? "" : Value(_result!);
        if (_references.Count > 0 && _result != "void")
        {
            // The value is complete before the references get theirs back.
            string name = NewName();
            Line($"{_result} {name} = {value};");
            value = name;
        }

        _moved.RemoveWhere(m => !_references.Any(r => IsPart(m, r)));
        Restore([]);
        _moved = saved;
        Line($"return {value};".Replace(" ;", ";", StringComparison.Ordinal));
    }

    /// <summary>What can be moved after two paths meet.</summary>
    private void Join(HashSet<string> other)
    {
        _moved.UnionWith(other);
        _moved.RemoveWhere(m => _moved.Any(o => o != m && IsPart(m, o)));
    }

    // --- Values ---

    /// <summary>A value of a type that moves. It can move something.</summary>
    private string Value(string type)
    {
        for (int i = 0; i < 3; i++)
        {
            switch (_random.Next(9))
            {
                case 0:
                    return New(type);
                case 1 when IsUnion(type):
                    return $"Program.Same{type}({Value(type)})";
                case 2 or 3 when IsUnion(type):
                    string converted = Pick(CasesOf(type));
                    string value = IsMoved(converted) ? Value(converted) : NewValue(converted, Number());
                    return Pick($"new {type}({value})", $"({type}){value}", $"new {type}({value})");
                case 2 when IsStruct(type):
                    return $"new {type}({Value(FieldsOf(type).First(f => f.Name == "A").Type)}, {Number()})";
                case 3 when IsStruct(type):
                    var parts = FieldsOf(type).Where(f => (IsStruct(f.Type) || f.Type is "Node?" or "Leaf?") && _random.Next(2) == 0).ToArray();
                    return $"new {type} {{ {string.Concat(parts.Select(f => $"{f.Name} = {Value(f.Type)}, "))}Number = {Number()} }}";
                case 2 or 3 when type == "Node":
                    return $"new Node({Number()}, {Value("U0")})";
                case 2 when type is "Node?" or "Leaf?":
                    return Value(type.TrimEnd('?'));
                case 4 when !IsReference(type) && FindPlace(t => t == type, IsOwned) is { } first:
                    // Each of the two is moved on one path. Behind a reference, only a statement can do that.
                    string condition = Condition();
                    var before = _moved.ToHashSet();
                    Move(type, first.Path);
                    var after = _moved;
                    _moved = before;
                    string other = FindPlace(t => t == type, IsOwned) is { } second ? second.Path : "";
                    if (other != "")
                    {
                        Move(type, other);
                    }

                    Join(after);
                    return $"({condition} ? {Moving(first.Path)} : {(other == "" ? New(type) : Moving(other))})";
                default:
                    if (FindPlace(t => t == type, CanMove) is { } place)
                    {
                        Move(type, place.Path);
                        return Moving(place.Path);
                    }

                    break;
            }
        }

        return New(type);
    }

    private string New(string type) => NewValue(type.TrimEnd('?'), Number());

    private static string NewValue(string type, string number) => type switch
    {
        "int" => $"({number})",
        "bool" => $"({number} % 2 == 0)",
        "Num" or "Text" or "Leaf" => $"new {type}({number})",
        _ => $"Program.Make{type}({number})",
    };

    private string Moving(string path) => clearsMovedPlaces ? $"Program.Moved(ref {path})" : path;

    private void Move(string type, string path)
    {
        _moved.RemoveWhere(m => IsPart(m, path));
        _moved.Add(path);
        _typeOf[path] = type;
    }

    /// <summary>What one can see of a value, as a number.</summary>
    private static string Number(string type, string path) => type switch
    {
        "int" => path,
        "bool" => $"({path} ? 1 : 2)",
        "string?" => $"({path} == null ? 4 : {path}.Length)",
        "List<int>?" => $"({path} == null ? 3 : {path}.Count)",
        "Node?" or "Leaf?" => $"({path} == null ? 5 : {path}.Value)",
        _ => path + ".Sum()",
    };

    private static string ShowText(string type, string path) => type switch
    {
        "int" or "string?" or "bool" => $"Console.Write($\"{{{path}}} \");",
        "Node?" or "Leaf?" => $"if ({path} != null) {{ {path}.Show(); }} else {{ Console.Write(\"- \"); }}",
        "List<int>?" => $"Console.Write({path} == null ? -1 : {path}.Count);",
        _ => path + ".Show();",
    };

    /// <summary>Changes objects of the case, but nothing that C# would have copied. Null if the case has none.</summary>
    private static string? ObjectChange(string type, string path, string number) =>
        type is "Node" or "Leaf" ? $"{path}.Raise({number});" : IsStruct(type) ? $"{path}.Touch({number});" : null;

    // --- Places ---
    private (string Type, string Path)? FindPlace(Func<string, bool> isWanted, Func<string, bool> canUse, bool isRead = false, bool isReferable = false)
    {
        var places = Places(isRead ? _variables.Concat(_readOnly) : _variables)
            .Where(p => isWanted(p.Type) && canUse(p.Path) && !(isReferable && (p.Path == "this" || p.Path.Contains("Property", StringComparison.Ordinal)))).ToArray();
        return places.Length == 0 ? null : Pick(places);
    }

    private IEnumerable<(string Type, string Path)> Places(IEnumerable<(string Type, string Path)> roots) =>
        roots.SelectMany(r => r.Type switch
        {
            "P0" or "P1" => Places(FieldsOf(r.Type).Select(f => (f.Type, $"{r.Path}.{f.Name}"))).Prepend(r),
            "Node" => [r, ("U0", r.Path + ".Next"), ("int", r.Path + ".Value")],
            "Leaf" => [r, ("int", r.Path + ".Value")],
            "Num" or "Text" => [r, ("int", r.Path + ".Number")],
            _ => new[] { r },
        });

    private bool CanRead(string path) =>
        !_moved.Any(m => Overlap(m, path)) && !_lent.Any(l => Overlap(l, path)) && !_loans.Any(l => l.IsExclusive && Overlap(l.Path, path));

    private bool CanChange(string path) => CanRead(path) && !_loans.Any(l => Overlap(l.Path, path));

    private bool CanMove(string path) => CanChange(path) && !_fixed.Any(f => IsPart(path, f.Name));

    /// <summary>Variables that belong to the method: no reference, no field of <c>this</c> and nothing in the shelf.</summary>
    private bool IsOwned(string path) => CanMove(path) && path[0] is 'v' or 'p' && !_references.Any(r => IsPart(path, r)) && CanMove(path);

    private static bool Overlap(string a, string b) => IsPart(a, b) || IsPart(b, a);

    /// <summary>Whether a place is another one or in it.</summary>
    private static bool IsPart(string part, string whole) =>
        part.StartsWith(whole, StringComparison.Ordinal) && (part.Length == whole.Length || part[whole.Length] == '.');

    private static bool IsUnion(string type) => type[0] == 'U';

    private static bool IsStruct(string type) => type is "P0" or "P1";

    private static bool IsReference(string type) => type is "Node" or "Leaf" or "Node?" or "Leaf?";

    private static bool IsMoved(string type) => IsUnion(type) || IsStruct(type) || type is "Node" or "Leaf";

    private bool HasNodeCase(string type) => IsUnion(type) && CasesOf(type).Contains("Node");

    private bool HasNode(string type) => IsUnion(type) && CasesOf(type).Any(c => c == "Node" || (IsStruct(c) && FieldsOf(c).Contains(("Node?", "A"))));

    private string[] CasesOf(string union) => _cases[union[1] - '0'];

    private (string Type, string Name)[] FieldsOf(string type) => _fields[type[1] - '0'];

    // --- Text and chance ---
    private string NewName(string prefix = "v") => prefix + _names++;

    private string Number() => _random.Next(4) == 0 ? Count + " % 50" : _random.Next(40).ToString(CultureInfo.InvariantCulture);

    private string Condition() => $"({Count} += {_random.Next(1, 5)}) % {_random.Next(2, 4)} == 0";

    private void Line(string text) => _code.Append(' ', _indent * 4).Append(text).Append('\n');

    private T Pick<T>(params T[] options) => options[_random.Next(options.Length)];

    private T[] Shuffle<T>(IEnumerable<T> items) => [.. items.OrderBy(_ => _random.Next())];

    /// <summary>Each of them or not.</summary>
    private T[] Some<T>(params T[] items) => [.. items.Where(_ => _random.Next(2) == 0)];
}

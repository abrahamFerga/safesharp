using System.Globalization;
using System.Text;

namespace SafeSharp.IntegrationTests;

/// <summary>
/// Random programs with structs that contain objects, arrays, lists, strings, numbers and other structs, see ADR-0030, section 2. They
/// move between locals, parts, fields of a class, parameters and results. The generator knows at every point what was moved on some
/// path: such a place is only used again after an assignment of the whole place. So every program is valid.
/// </summary>
/// <param name="clearsMovedPlaces">
/// Whether each move writes the default value into its place, as the native program does. On .NET the output must be the same as
/// without it. If it is not, the program uses something that it has moved, and the generator is wrong.
/// </param>
internal sealed class MovedStructProgramGenerator(int seed, bool clearsMovedPlaces = false)
{
    private const int Structs = 4;

    private const string Prelude = """
        using System;
        using System.Collections.Generic;

        sealed class Node
        {
            public int Value;
            public string? Name;
            public S0 Next;
            public Node(int value) { Value = value; }
        }


        """;

    private const string Helpers = """
            public static int Seen(int value) { Console.Write(value % 100); Console.Write(' '); return value; }
            public static int UseNode(Node? node) => node == null ? -1 : node.Value + node.Next.Sum();
            public static int UseArray(int[]? items) => items == null ? -2 : items.Length;
            public static int UseList(List<int>? items) => items == null ? -3 : items.Count;
            public static void ChangeNode(ref Node? node, int n) { if (node == null) { node = new Node(n); } else if (n % 5 == 0) { node = null; } else { node.Value += n; node.Name += n % 10; } }
            public static void ChangeArray(ref int[]? items, int n) { if (items == null || items.Length == 0) { items = new int[2]; } else { items[0] += n; } }
            public static void ChangeList(ref List<int>? items, int n) { if (items == null || items.Count > 5) { items = new List<int>(); } items.Add(n); }
            public static void ShowNode(in Node? node)
            {
                if (node == null) { Console.Write("- "); return; }
                Console.Write($"({node.Value} {node.Name} ");
                ShowS0(in node.Next);
                Console.Write(") ");
            }

            public static void ShowArray(in int[]? items) { if (items == null) { Console.Write("- "); return; } foreach (int i in items) { Console.Write($"{i},"); } Console.Write(' '); }
            public static void ShowList(in List<int>? items) { if (items == null) { Console.Write("- "); return; } foreach (int i in items) { Console.Write($"{i};"); } Console.Write(' '); }

        """;

    private static readonly string[] Owners = ["Node?", "int[]?", "List<int>?"];

    private readonly Random _random = new(seed);
    private readonly StringBuilder _code = new();
    private readonly StringBuilder _types = new(Prelude);
    private readonly List<(string Type, string Name)>[] _fields = new List<(string, string)>[Structs];
    private readonly List<Method> _methods = [];

    /// <summary>Everything that can be used here, without the variables that only can be read.</summary>
    private readonly List<(string Type, string Path)> _variables = [];
    private readonly List<(string Type, string Path)> _readOnly = [];

    /// <summary>What was moved on some path to this point. A place in here is no part of another one in here.</summary>
    private HashSet<string> _moved = [];

    /// <summary>What the arguments of the current call lend until it returns.</summary>
    private readonly List<string> _lent = [];
    private int _indent;
    private int _names;

    private sealed record Method(string Name, string Result, (string Modifier, string Type)[] Parameters, string? Receiver = null);

    public string Generate()
    {
        for (int i = 0; i < Structs; i++)
        {
            ChooseFields(i);
        }

        var program = new StringBuilder();
        for (int i = 0; i < Structs; i++)
        {
            DeclareStruct(i);
        }

        DeclareShelf();
        for (int i = 0; i < 6; i++)
        {
            WriteMethod(i);
        }

        WriteMain();
        program.Append(_types).Append("static class Program\n{\n").Append(Helpers);
        for (int i = 0; i < Structs; i++)
        {
            WriteStructHelpers(program, i);
        }

        if (clearsMovedPlaces)
        {
            foreach (string type in Enumerable.Range(0, Structs).Select(i => "S" + i).Concat(Owners))
            {
                program.Append($"    public static {type} Moved(ref {type} place) {{ var value = place; place = default; return value; }}\n");
            }
        }

        return program.Append(_code).Append("}\n").ToString();
    }

    private void ChooseFields(int index)
    {
        // The first struct always has a node, whose class contains this struct.
        List<string> types = [index == 0 ? "Node?" : Pick(Owners)];
        for (int i = _random.Next(1, 5); i > 0; i--)
        {
            types.Add(_random.Next(index > 0 ? 9 : 6) switch
            {
                < 3 => Pick(Owners),
                3 => "string?",
                4 => "int",
                5 => Pick("bool", "long"),
                _ => "S" + _random.Next(index),
            });
        }

        if (index > 0 && !types.Any(t => t[0] == 'S'))
        {
            types.Add("S" + (index - 1));
        }

        _fields[index] = [.. types.OrderBy(_ => _random.Next()).Select((t, i) => (t, "F" + i)), ("int", "Number")];
    }

    private void DeclareStruct(int index)
    {
        string name = "S" + index;
        var owner = _fields[index].First(f => Owners.Contains(f.Type));
        string sum = string.Concat(_fields[index].Select(f => f.Type switch
        {
            "Node?" => $" + ({f.Name} == null ? 1 : {f.Name}.Value)",
            "int[]?" => $" + ({f.Name} == null ? 2 : {f.Name}.Length)",
            "List<int>?" => $" + ({f.Name} == null ? 3 : {f.Name}.Count)",
            "string?" => $" + ({f.Name} == null ? 4 : {f.Name}.Length)",
            "bool" => $" + ({f.Name} ? 5 : 6)",
            "long" => $" + (int){f.Name}",
            "int" => $" + {f.Name}",
            _ => $" + {f.Name}.Sum()",
        }));

        _types.Append($"struct {name}\n{{\n");
        foreach (var (type, field) in _fields[index])
        {
            _types.Append($"    public {type} {field};\n");
        }

        // The constructor leaves the other fields out.
        _types.Append($"    public {name}({owner.Type} owner, int number) {{ {owner.Name} = owner; Number = number; }}\n");
        _types.Append($"    public readonly int Sum() => 0{sum};\n");
        _types.Append($"    public readonly {owner.Type} Lent() => {owner.Name};\n");
        _types.Append("    public void Step(int n)\n    {\n");
        int start = _code.Length;
        _indent = 2;
        foreach (var (type, field) in _fields[index])
        {
            _variables.Add((type, field));
        }

        _level = index;
        Block(_random.Next(2, 5), 1, []);
        _level = Structs;
        Restore([]);
        _types.Append(_code.ToString(start, _code.Length - start)).Append("    }\n}\n\n");
        _code.Length = start;
        Reset();
    }

    /// <summary>How many of the structs can be used. <c>Step</c> only uses those before its own struct, so it cannot call itself.</summary>
    private int _level = Structs;

    private void DeclareShelf()
    {
        _types.Append("sealed class Shelf\n{\n");
        for (int i = 0; i < Structs; i++)
        {
            _types.Append($"    public S{i} Field{i};\n    public S{i} Property{i} {{ get; set; }}\n    private readonly S{i} _fixed{i};\n");
        }

        string parameters = string.Join(", ", Enumerable.Range(0, Structs).Select(i => $"S{i} s{i}"));
        _types.Append($"    public Shelf({parameters}) {{ {string.Concat(Enumerable.Range(0, Structs).Select(i => $"_fixed{i} = s{i}; _fixed{i}.Number++; "))}}}\n");
        _types.Append($"    public int Fixed() => {string.Join(" + ", Enumerable.Range(0, Structs).Select(i => $"_fixed{i}.Sum()"))};\n");
        for (int i = 0; i < Structs; i++)
        {
            _types.Append($"    public S{i} Exchange{i}(S{i} s) {{ var old = Field{i}; Field{i} = s; Field{i}.Number++; return old; }}\n");
        }

        _types.Append("}\n\n");
    }

    private void WriteStructHelpers(StringBuilder program, int index)
    {
        string shown = string.Concat(_fields[index].Select(f => f.Type switch
        {
            "Node?" => $"ShowNode(in s.{f.Name}); ",
            "int[]?" => $"ShowArray(in s.{f.Name}); ",
            "List<int>?" => $"ShowList(in s.{f.Name}); ",
            ['S', ..] => $"Show{f.Type}(in s.{f.Name}); ",
            _ => $"Console.Write($\"{{s.{f.Name}}} \"); ",
        }));
        string made = string.Join(", ", _fields[index].Select(f => f.Name + " = " + f.Type switch
        {
            "Node?" => "n % 3 == 0 ? null : new Node(n) { Name = \"n\" + n % 10 }",
            "int[]?" => "new int[n & 3]",
            "List<int>?" => "n % 4 == 1 ? null : new List<int> { n, n + 1 }",
            "string?" => "n % 5 == 0 ? null : \"t\" + n % 100",
            "bool" => "n % 2 == 0",
            "long" => "n * 5L",
            "int" => "n",
            _ => $"Make{f.Type}(n + 1)",
        }));
        program.Append($"    public static void ShowS{index}(in S{index} s) {{ Console.Write('['); {shown}Console.Write(\"] \"); }}\n");
        program.Append($"    public static S{index} MakeS{index}(int n) => new S{index} {{ {made} }};\n");
        program.Append($"    public static int UseS{index}(S{index} s) => s.Sum();\n");
        program.Append($"    public static S{index} SameS{index}(S{index} s) {{ s.Number++; return s; }}\n");
        program.Append($"    public static void ChangeS{index}(ref S{index} s, int n) {{ if (n % 7 == 0) {{ s = MakeS{index}(n); }} else {{ s.Step(n); }} }}\n");
        program.Append($"    public static bool TryMakeS{index}(int n, out S{index} s) {{ if (n % 3 == 0) {{ s = default; return false; }} s = MakeS{index}(n); return true; }}\n");
        program.Append($"    public static void ExchangeS{index}(ref S{index} a, ref S{index} b) {{ var c = a; a = b; b = c; }}\n\n");
    }

    private void WriteMethod(int index)
    {
        string result = "S" + _random.Next(Structs);
        var parameters = Enumerable.Range(0, _random.Next(1, 4))
            .Select(_ => (Modifier: Pick("", "", "ref ", "in ", "out "), Type: _random.Next(4) == 0 ? Pick(Owners) : "S" + _random.Next(Structs))).ToArray();
        _code.Append($"    static {result} M{index}({string.Concat(parameters.Select((p, i) => $"{p.Modifier}{p.Type} p{i}, "))}int n)\n    {{\n");
        _indent = 2;
        List<string> references = [];
        for (int i = 0; i < parameters.Length; i++)
        {
            (parameters[i].Modifier == "in " ? _readOnly : _variables).Add((parameters[i].Type, "p" + i));
            if (parameters[i].Modifier is "ref " or "out ")
            {
                references.Add("p" + i);
            }

            if (parameters[i].Modifier == "out ")
            {
                Line($"p{i} = {New(parameters[i].Type)};");
            }
        }

        _result = result;
        _references = references;
        Block(_random.Next(3, 7), 2, []);
        Return();
        _result = null;
        _references = [];
        _code.Append("    }\n\n");
        Reset();
        _methods.Add(new Method("M" + index, result, parameters));
    }

    private void WriteMain()
    {
        _code.Append("    static int Main()\n    {\n        int n = 1;\n");
        _indent = 2;
        Line($"var shelf = new Shelf({string.Join(", ", Enumerable.Range(0, Structs).Select(i => $"MakeS{i}({i + 3})"))});");
        for (int i = 0; i < Structs; i++)
        {
            _variables.Add(("S" + i, "shelf.Field" + i));
            _readOnly.Add(("S" + i, "shelf.Property" + i));
        }

        for (int i = 0; i < Structs; i++)
        {
            Declare("S" + i);
        }

        _hasShelf = true;
        Block(28, 3, []);
        _hasShelf = false;
        ShowAll();
        foreach (string path in _moved.Where(m => IsPart(m, "shelf")).ToArray())
        {
            Line($"{path} = {New(AllPlaces().First(p => p.Path == path).Type)};");
        }

        Line("Console.WriteLine($\"{n % 1000} {shelf.Fixed()}\");");
        _code.Append("        return 0;\n    }\n");
        Reset();
    }

    private bool _hasShelf;
    private string? _result;
    private List<string> _references = [];

    private void Reset()
    {
        _variables.Clear();
        _readOnly.Clear();
        _moved.Clear();
    }

    /// <summary>Statements with their own scope.</summary>
    /// <param name="loop">What was moved before the loop around it; other places must have a value again before the next round. Null outside of loops.</param>
    private void Block(int count, int depth, HashSet<string>[] loop)
    {
        int variables = _variables.Count;
        for (int i = 0; i < count; i++)
        {
            Statement(depth, loop);
        }

        foreach (var (_, path) in _variables.Skip(variables))
        {
            _moved.RemoveWhere(m => IsPart(m, path));
        }

        _variables.RemoveRange(variables, _variables.Count - variables);
    }

    private void Statement(int depth, HashSet<string>[] loop)
    {
        switch (_random.Next(depth > 0 ? 25 : 20))
        {
            case 0 or 1:
                Declare(AnyType());
                break;
            case 2 or 3 or 4 or 5:
                Assign();
                break;
            case 6:
                UseByValue();
                break;
            case 7 or 8:
                CallMethod();
                break;
            case 9:
                if (FindPlace(IsStruct) is { } stepped)
                {
                    Line($"{stepped.Path}.Step({Number()});");
                }

                break;
            case 10 or 11:
                if (FindPlace(t => IsStruct(t) || Owners.Contains(t)) is { } changed)
                {
                    Line($"Program.Change{Suffix(changed.Type)}(ref {changed.Path}, {Number()});");
                }

                break;
            case 12:
                ReadSomething();
                break;
            case 13:
                ShowSome();
                break;
            case 14:
                ThroughReference();
                break;
            case 15:
                ExchangeTwo();
                break;
            case 16:
                TryMake();
                break;
            case 17:
                InsideNode();
                break;
            case 18:
                Discard();
                break;
            case 19:
                UseShelf();
                break;
            case 20 or 21 or 22:
                Branch(depth, loop);
                break;
            default:
                Loop(depth);
                break;
        }
    }

    private void Declare(string type)
    {
        string name = "v" + _names++;
        string value = _random.Next(6) == 0 ? "default" : Value(type);
        Line($"{type} {name} = {value};");
        _variables.Add((type, name));
    }

    private void Assign()
    {
        var before = _moved.ToHashSet();
        var type = _random.Next(6) == 0 ? Pick("int", "string?") : AnyType();
        string value = type is "int" or "string?" ? Scalar(type) : _random.Next(8) == 0 ? "default" : Value(type);

        // The value can have moved the target or its parts, but nothing around it.
        var targets = AllPlaces().Where(p => p.Type == type && !_moved.Any(m => m != p.Path && IsPart(p.Path, m))).ToArray();
        var wanted = targets.Where(p => _moved.Any(m => IsPart(m, p.Path))).ToArray();
        if (targets.Length == 0 || (type is "int" or "string?" && targets.All(p => _moved.Contains(p.Path))))
        {
            _moved = before;
            return;
        }

        var target = Pick(wanted.Length > 0 && _random.Next(2) == 0 ? wanted : targets);
        Line($"{target.Path} = {value};");
        _moved.RemoveWhere(m => IsPart(m, target.Path));
    }

    private void UseByValue()
    {
        if (FindPlace(t => IsStruct(t) || Owners.Contains(t)) is { } place)
        {
            string value = Value(place.Type);
            Line($"{Count} += Program.Use{Suffix(place.Type)}({value});");
        }
    }

    private void CallMethod()
    {
        if (_methods.Count == 0)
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

        string name = "v" + _names++;
        Line($"{method.Result} {name} = {call};");
        _variables.Add((method.Result, name));
    }

    /// <summary>A call whose arguments do not touch what earlier arguments lend. Null if a place for one is missing.</summary>
    private string? Call(Method method)
    {
        var arguments = new List<string>();
        int lent = _lent.Count;
        foreach (var (modifier, type) in method.Parameters)
        {
            if (modifier == "")
            {
                arguments.Add(Value(type));
                continue;
            }

            // An out argument is a whole variable.
            var place = modifier == "in " ? FindPlace(t => t == type, _variables.Concat(_readOnly.Where(r => !r.Path.Contains("Property", StringComparison.Ordinal)))) : modifier == "ref " ? FindPlace(t => t == type) : FindVariable(type);
            if (place is not { } found)
            {
                _lent.RemoveRange(lent, _lent.Count - lent);
                return null;
            }

            arguments.Add(modifier + found.Path);
            _lent.Add(found.Path);
        }

        _lent.RemoveRange(lent, _lent.Count - lent);
        return $"{method.Name}({string.Concat(arguments.Select(a => a + ", "))}{Number()})";
    }

    private void ReadSomething()
    {
        if (FindPlace(IsStruct, _variables.Concat(_readOnly)) is not { } place)
        {
            return;
        }

        if (_random.Next(3) > 0)
        {
            Line($"{Count} += {place.Path}.Sum() + {place.Path}.Number;");
            return;
        }

        string name = "lent" + _names++;
        string owner = _fields[place.Type[1] - '0'].First(f => Owners.Contains(f.Type)).Type;
        Line($"{{ var {name} = {place.Path}.Lent(); if ({name} != null) {{ {Count} += {name}.{(owner == "Node?" ? "Value" : owner == "int[]?" ? "Length" : "Count")}; }} }}");
    }

    private void ShowSome()
    {
        if (FindPlace(t => IsStruct(t) || Owners.Contains(t), _variables.Concat(_readOnly.Where(r => !r.Path.Contains("Property", StringComparison.Ordinal)))) is { } place)
        {
            Line($"Program.Show{Suffix(place.Type)}(in {place.Path}); Console.WriteLine();");
        }
    }

    private void ShowAll()
    {
        foreach (var (type, path) in _variables.Where(v => (IsStruct(v.Type) || Owners.Contains(v.Type)) && IsUsable(v.Path)).ToArray())
        {
            Line($"Console.Write(\"{path} \"); Show{Suffix(type)}(in {path}); Console.WriteLine();");
        }
    }

    private void ThroughReference()
    {
        if (FindPlace(IsStruct) is not { } place)
        {
            return;
        }

        string name = "r" + _names++;
        string change = Pick($"{name}.Step({Number()});", $"Program.Change{place.Type}(ref {name}, {Number()});", $"{name}.Number += {Number()};", $"{name} = Program.Make{place.Type}({Number()});", $"{name} = default;");
        Line($"{{ ref {place.Type} {name} = ref {place.Path}; {change} {Count} += {name}.Sum(); }}");
        name += "s";
        Line($"{{ ref readonly {place.Type} {name} = ref {place.Path}; {Count} += {name}.Number; Program.Show{place.Type}(in {name}); }}");
    }

    private void ExchangeTwo()
    {
        if (FindPlace(IsStruct) is not { } first)
        {
            return;
        }

        _lent.Add(first.Path);
        if (FindPlace(t => t == first.Type) is { } second)
        {
            Line($"Program.Exchange{first.Type}(ref {first.Path}, ref {second.Path});");
        }

        _lent.Clear();
    }

    private void TryMake()
    {
        // Only a whole variable can be such an argument. It does not matter whether something was moved out of it.
        var variables = _variables.Where(v => IsStruct(v.Type) && v.Path[0] == 'v').ToArray();
        if (variables.Length > 0)
        {
            var (assigned, path) = Pick(variables);
            Line($"if (Program.TryMake{assigned}({Number()}, out {path})) {{ {Count}++; }}");
            _moved.RemoveWhere(m => IsPart(m, path));
        }

        if (_level == 0)
        {
            return;
        }

        string type = "S" + _random.Next(_level);
        string name = "v" + _names++;
        Line($"{Count} += Program.TryMake{type}({Number()}, out var {name}) ? 1 : 2;");
        _variables.Add((type, name));
    }

    /// <summary>The struct in the object of a place, which can be null.</summary>
    private void InsideNode()
    {
        if (FindPlace(t => t == "Node?") is not { } node)
        {
            return;
        }

        string name = "v" + _names++;
        switch (_random.Next(3))
        {
            case 0:
                Line($"if ({node.Path} != null) {{ var {name} = {Moving(node.Path + ".Next")}; {node.Path}.Next = default; {Count} += Program.UseS0({name}); }}");
                break;
            case 1:
                Line($"if ({node.Path} != null) {{ {node.Path}.Next = Program.MakeS0({Number()}); {Count} += {node.Path}.Next.Sum(); }}");
                break;
            default:
                _lent.Add(node.Path);
                if (FindPlace(t => t == "S0") is { } from)
                {
                    // The place is only moved on one of the two paths.
                    Line($"if ({node.Path} != null) {{ {node.Path}.Next = {Moving(from.Path)}; }}");
                    Move(from.Path);
                }

                _lent.Clear();
                break;
        }
    }

    private void Discard()
    {
        if (FindPlace(t => IsStruct(t) || Owners.Contains(t)) is { } place)
        {
            Line($"_ = {place.Path};");
        }
    }

    private void UseShelf()
    {
        if (!_hasShelf)
        {
            return;
        }

        int i = _random.Next(Structs);
        if (_random.Next(2) == 0)
        {
            Line($"shelf.Property{i} = {Value("S" + i)};");
        }
        else if (IsUsable("shelf.Field0") && IsUsable("shelf.Field1") && IsUsable("shelf.Field2") && IsUsable("shelf.Field3"))
        {
            // The method needs the whole shelf, so nothing in it can move into the argument.
            string name = "v" + _names++;
            _lent.Add("shelf");
            Line($"var {name} = shelf.Exchange{i}({Value("S" + i)});");
            _lent.Clear();
            _variables.Add(("S" + i, name));
        }
    }

    private void Branch(int depth, HashSet<string>[] loop)
    {
        Line($"if ({Condition()})");
        var before = _moved.ToHashSet();
        Line("{");
        _indent++;
        Block(_random.Next(1, 4), depth - 1, loop);
        bool leaves = false;
        if (loop.Length > 0 && _random.Next(2) == 0)
        {
            if (_random.Next(2) == 0)
            {
                Restore(loop[0]);
                Line("continue;");
            }
            else
            {
                loop[1].UnionWith(_moved);
                Line("break;");
            }

            leaves = true;
        }
        else if (_result != null && _random.Next(4) == 0)
        {
            Return();
            leaves = true;
        }

        _indent--;
        Line("}");
        var first = leaves ? [] : _moved;
        _moved = before.ToHashSet();
        if (_random.Next(2) == 0)
        {
            Line("else");
            Line("{");
            _indent++;
            Block(_random.Next(1, 4), depth - 1, loop);
            _indent--;
            Line("}");
        }

        Join(first);
    }

    private void Loop(int depth)
    {
        string name = "i" + _names++;
        Line($"for (int {name} = 0; {name} < {_random.Next(1, 4)}; {name}++)");
        Line("{");
        _indent++;
        var before = _moved.ToHashSet();
        var atBreak = new HashSet<string>();
        Block(_random.Next(2, 6), depth - 1, [before, atBreak]);
        Restore(before);
        _indent--;
        Line("}");
        Join(before);

        // Variables of the loop are gone.
        atBreak.RemoveWhere(m => !_variables.Any(v => IsPart(m, v.Path)));
        Join(atBreak);
    }

    /// <summary>Gives everything a new value that was moved and is not in the given set.</summary>
    private void Restore(HashSet<string> allowed)
    {
        foreach (string path in _moved.Where(m => !allowed.Any(a => IsPart(m, a))).Order(StringComparer.Ordinal).ToArray())
        {
            Line($"{path} = {New(AllPlaces().First(p => p.Path == path).Type)};");
            _moved.Remove(path);
        }
    }

    private void Return()
    {
        string value = Value(_result!);
        var saved = _moved.ToHashSet();

        // The value is complete before the references get theirs back.
        string name = "result" + _names++;
        Line($"{_result} {name} = {value};");
        _moved.RemoveWhere(m => !_references.Any(r => IsPart(m, r)));
        Restore([]);
        _moved = saved;
        Line($"return {name};");
    }

    /// <summary>What can be moved after two paths meet.</summary>
    private void Join(HashSet<string> other)
    {
        _moved.UnionWith(other);
        _moved.RemoveWhere(m => _moved.Any(o => o != m && IsPart(m, o)));
    }

    /// <summary>A value of a struct or an owner. It can move something.</summary>
    private string Value(string type)
    {
        for (int i = 0; i < 3; i++)
        {
            switch (_random.Next(7))
            {
                case 0:
                    return New(type);
                case 1 when IsStruct(type):
                    return $"Program.Same{type}({Value(type)})";
                case 2 when IsStruct(type):
                    var owner = _fields[type[1] - '0'].First(f => Owners.Contains(f.Type));
                    return $"new {type}({Value(owner.Type)}, {Number()})";
                case 3 when IsStruct(type):
                    var parts = _fields[type[1] - '0'].Where(f => (IsStruct(f.Type) || Owners.Contains(f.Type)) && _random.Next(2) == 0).ToArray();
                    return $"new {type} {{ {string.Concat(parts.Select(f => $"{f.Name} = {Value(f.Type)}, "))}Number = {Number()} }}";
                case 4 when FindPlace(t => t == type, Owned()) is { } first:
                    // Each of the two is moved on one path. Behind a reference, only a statement can do that.
                    string condition = Condition();
                    var before = _moved.ToHashSet();
                    Move(first.Path);
                    var after = _moved;
                    _moved = before;
                    string other = FindPlace(t => t == type, Owned()) is { } second ? second.Path : "";
                    if (other != "")
                    {
                        Move(other);
                    }

                    Join(after);
                    return $"({condition} ? {Moving(first.Path)} : {(other == "" ? New(type) : Moving(other))})";
                default:
                    if (FindPlace(t => t == type) is { } place)
                    {
                        Move(place.Path);
                        return Moving(place.Path);
                    }

                    break;
            }
        }

        return New(type);
    }

    private string AnyType() => _random.Next(5) == 0 || _level == 0 ? Pick(Owners) : "S" + _random.Next(_level);

    private string New(string type) => type switch
    {
        "Node?" => $"new Node({Number()})",
        "int[]?" => $"new int[{_random.Next(1, 5)}]",
        "List<int>?" => $"new List<int> {{ {Number()} }}",
        _ => $"Program.Make{type}({Number()})",
    };

    private string Scalar(string type)
    {
        var found = FindPlace(t => t == type, _variables.Concat(_readOnly));
        return type == "int"
            ? found is { } number ? $"{number.Path} + {Number()}" : Number()
            : found is { } text ? $"{text.Path} + {Number()}" : $"\"s\" + {Number()}";
    }

    private string Moving(string path) => clearsMovedPlaces ? $"Program.Moved(ref {path})" : path;

    private void Move(string path)
    {
        _moved.RemoveWhere(m => IsPart(m, path));
        _moved.Add(path);
    }

    /// <summary>A place of the type that nobody has moved, not even a part of it, and that no argument lends.</summary>
    private (string Type, string Path)? FindPlace(Func<string, bool> isWanted, IEnumerable<(string Type, string Path)>? roots = null)
    {
        var places = Places(roots ?? _variables).Where(p => isWanted(p.Type) && IsUsable(p.Path) && !_lent.Any(l => Overlap(l, p.Path))).ToArray();
        return places.Length == 0 ? null : Pick(places);
    }

    private (string Type, string Path)? FindVariable(string type)
    {
        var variables = _variables.Where(v => v.Type == type && v.Path[0] == 'v' && IsUsable(v.Path) && !_lent.Any(l => Overlap(l, v.Path))).ToArray();
        return variables.Length == 0 ? null : Pick(variables);
    }

    private IEnumerable<(string Type, string Path)> AllPlaces() => Places(_variables);

    private IEnumerable<(string Type, string Path)> Places(IEnumerable<(string Type, string Path)> roots) =>
        roots.SelectMany(r => IsStruct(r.Type) ? Places(_fields[r.Type[1] - '0'].Select(f => (f.Type, $"{r.Path}.{f.Name}"))).Prepend(r) : [r]);

    private bool IsUsable(string path) => !_moved.Any(m => Overlap(m, path));

    /// <summary>Variables that belong to the method: not a field of <c>this</c>, and no reference.</summary>
    private IEnumerable<(string Type, string Path)> Owned() => _variables.Where(v => v.Path[0] is 'v' or 's' || (v.Path[0] == 'p' && !_references.Contains(v.Path)));

    private static bool Overlap(string a, string b) => IsPart(a, b) || IsPart(b, a);

    /// <summary>Whether a place is another one or in it.</summary>
    private static bool IsPart(string part, string whole) =>
        part.StartsWith(whole, StringComparison.Ordinal) && (part.Length == whole.Length || part[whole.Length] == '.');

    private static bool IsStruct(string type) => type[0] == 'S';

    private static string Suffix(string type) => type switch { "Node?" => "Node", "int[]?" => "Array", "List<int>?" => "List", _ => type };

    /// <summary>The variable that every round and call changes.</summary>
    private const string Count = "n";

    private string Number() => _random.Next(4) == 0 ? "n % 50" : _random.Next(40).ToString(CultureInfo.InvariantCulture);

    private string Condition() => $"(n += {_random.Next(1, 5)}) % {_random.Next(2, 4)} == 0";

    private void Line(string text) => _code.Append(' ', _indent * 4).Append(text).Append('\n');

    private T Pick<T>(params T[] options) => options[_random.Next(options.Length)];
}

using System.Text;

namespace SafeSharp.IntegrationTests;

/// <summary>
/// Random programs with results and options whose value or error is or has an object, see ADR-0030, section 9. The results move between locals,
/// fields, parameters and results of methods; patterns look at them, change the objects in them and take their contents; Unwrap() takes them.
/// The generator decides for each variable of a pattern whether it lends or owns, and only writes uses that fit: a result whose case is lent
/// changes only after the scope of the variable, and a result that was taken on some path is only used again after an assignment.
/// So every program is valid.
/// </summary>
/// <param name="clearsMovedPlaces">
/// Whether each move writes the default value into its place. On .NET the output must be the same as without it. If it is not, the program
/// uses something that it has moved, and the generator is wrong.
/// </param>
internal sealed class ResultObjectProgramGenerator(int seed, bool clearsMovedPlaces = false)
{
    private const int Outcomes = 4;

    /// <summary>The variable that every round and call changes.</summary>
    private const string Count = "n";

    private const string Prelude = """
        using System;
        using System.Collections.Generic;
        using SafeSharp;

        sealed class Node
        {
            public int Value;
            public Node? Next;
            public Node(int value, Node? next) { Value = value; Next = next; }
            public int Sum() => Next == null ? Value : Value * 3 + Next.Sum();
            public void Raise(int n) { Value += n; if (Next != null) { Next.Value ^= n; } }
        }

        sealed class Cell
        {
            public string Name;
            public Result<Cell, int> Next;
            public Cell(int number, Result<Cell, int> next) { Name = $"c{number}"; Next = next; }
            public int Sum() => Name.Length + (Next is Ok<Cell> ok ? ok.Value.Sum() * 2 : Next.UnwrapErr());
            public void Raise(int n) { Name += "."; if (Next is Ok<Cell> ok) { ok.Value.Raise(n); } else { Next = new Err<int>(n); } }
        }

        struct Pair
        {
            public Node? Left;
            public int Number;
            public string? Name;
            public Pair(Node? left, int number) { Left = left; Number = number; Name = "p" + number; }
            public readonly int Sum() => Number + (Name == null ? 0 : Name.Length) + (Left == null ? 0 : Left.Sum());
            public void Bump() { Number++; }
        }

        struct Point
        {
            public int X;
            public string? Name;
            public Point(int x) { X = x; Name = $"x{x}"; }
            public readonly int Sum() => X + (Name == null ? 0 : Name.Length);
        }

        union Shape(Node, Pair, int)
        {
            public readonly int Sum() => this switch { Node node => node.Sum(), Pair pair => pair.Sum() * 2, int number => number };
            public void Raise(int n) { if (this is Node node) { node.Raise(n); } if (this is Pair pair && pair.Left != null) { pair.Left.Raise(n); } }
        }


        """;

    /// <param name="New">Makes a value from a number between 0 and 15.</param>
    /// <param name="Number">A number that depends on everything in the value of a place.</param>
    /// <param name="Changes">Statements that change the objects in the value of a place, but not the value itself.</param>
    /// <param name="Part">An object in it that can be taken alone.</param>
    private sealed record Content(string Type, bool Moves, Func<string, string> New, Func<string, string> Number, Func<string, string, string>[] Changes, string? Part = null);

    /// <param name="Type">Like Ok&lt;Node&gt;.</param>
    /// <param name="Member">The property with the content.</param>
    private sealed record Case(string Type, string Member, Content? Content, string Test, string Unwrap)
    {
        public bool Moves => Content is { Moves: true };
    }

    private sealed record Outcome(int Index, string Type, Case[] Cases);

    private static readonly Content[] Contents =
    [
        new("Node", true, n => $"MakeNode({n})", p => $"{p}.Sum()",
            [(p, n) => $"{p}.Raise({n});", (p, n) => $"{p}.Value -= {n};", (p, n) => $"{p}.Next = new Node({n}, null);", (p, _) => $"{p}.Next = null;"], ".Next"),
        new("Node?", true, n => $"({n} % 3 == 0 ? null : MakeNode({n}))", p => $"({p} == null ? -1 : {p}.Sum())",
            [(p, n) => $"if ({p} != null) {{ {p}.Raise({n}); }}"]),
        new("Cell", true, n => $"MakeCell({n})", p => $"{p}.Sum()",
            [(p, n) => $"{p}.Raise({n});", (p, n) => $"{p}.Next = new Err<int>({n});", (p, n) => $"{p}.Next = new Ok<Cell>(MakeCell({n} & 3));"]),
        new("Pair", true, n => $"new Pair({n} % 3 == 0 ? null : MakeNode({n}), {n})", p => $"{p}.Sum()",
            [(p, n) => $"if ({p}.Left != null) {{ {p}.Left.Raise({n}); }}", (p, n) => $"if ({p}.Left != null) {{ {p}.Left.Next = new Node({n}, null); }}"], ".Left"),
        new("Shape", true, n => $"MakeShape({n})", p => $"{p}.Sum()",
            [(p, n) => $"if ({p} is Node @) {{ @.Raise({n}); }}", (p, n) => $"if ({p} is Pair @ && @.Left != null) {{ @.Left.Raise({n}); }}"]),
        new("Option<Node>", true, n => $"MakeOption({n})", p => $"({p} is Some<Node> @ ? @.Value.Sum() : -2)",
            [(p, n) => $"if ({p} is Some<Node> @) {{ @.Value.Raise({n}); }}"]),
        new("List<int>", true, n => $"new List<int> {{ {n}, 1 }}", p => $"({p}.Count * 100 + {p}[0])",
            [(p, n) => $"{p}.Add({n});", (p, n) => $"{p}[0] += {n};"]),
        new("int[]", true, n => $"new int[] {{ {n}, 2 }}", p => $"({p}.Length * 100 + {p}[0])",
            [(p, n) => $"{p}[0] += {n};"]),
        new("Point", false, n => $"new Point({n})", p => $"{p}.Sum()", []),
        new("string", false, n => $"$\"s{{{n}}}\"", p => $"{p}.Length", []),
        new("int", false, n => $"({n})", p => p, []),
    ];

    private readonly Random _random = new(seed);
    private readonly StringBuilder _code = new();
    private readonly Outcome[] _outcomes = new Outcome[Outcomes];
    private readonly List<Method> _methods = [];

    /// <summary>The places that can be changed and moved here. A variable of a pattern that owns is one of them.</summary>
    private readonly List<(string Type, string Path)> _variables = [];
    private readonly List<(string Type, string Path)> _readOnly = [];

    /// <summary>Variables of patterns through which objects change. Moving a part of one would make it own.</summary>
    private readonly List<(string Type, string Path)> _changing = [];

    /// <summary>What the variables of patterns lend.</summary>
    private readonly List<(string Path, bool IsExclusive)> _loans = [];

    /// <summary>What was moved on some path to this point.</summary>
    private HashSet<string> _moved = [];

    /// <summary>Places that belong to somebody else and must have a value when the method returns.</summary>
    private readonly List<string> _references = [];
    private bool _keepsReferences;
    private bool _callsMethods;
    private int _indent;
    private int _names;

    private sealed record Method(string Name, Outcome Result, (string Modifier, Outcome Type)[] Parameters);

    public string Generate()
    {
        for (int i = 0; i < Outcomes; i++)
        {
            _outcomes[i] = ChooseOutcome(i);
        }

        string shelf = Captured(WriteShelf);
        string methods = Captured(() =>
        {
            for (int i = 0; i < 5; i++)
            {
                WriteMethod(i);
            }

            WriteMain();
        });
        return $"{Prelude}{shelf}static class Program\n{{\n{Helpers()}{methods}}}\n";
    }

    private Outcome ChooseOutcome(int index)
    {
        while (true)
        {
            // No two are the same, because the names of the helpers come from the index.
            Content value = Pick(Contents), error = Pick(Contents);
            if (_random.Next(3) == 0 && value.Moves)
            {
                string option = $"Option<{value.Type}>";
                if (_outcomes.All(o => o?.Type != option) && Contents.All(c => c.Type != option))
                {
                    return new Outcome(index, option, [new($"Some<{value.Type}>", "Value", value, "IsSome", "Unwrap()"), new("None", "", null, "IsNone", "")]);
                }
            }
            else if (value.Moves || error.Moves)
            {
                string result = $"Result<{value.Type}, {error.Type}>";
                if (_outcomes.All(o => o?.Type != result))
                {
                    return new Outcome(index, result, [new($"Ok<{value.Type}>", "Value", value, "IsOk", "Unwrap()"), new($"Err<{error.Type}>", "Error", error, "IsErr", "UnwrapErr()")]);
                }
            }
        }
    }

    // --- Declarations ---
    private string Helpers()
    {
        var text = new StringBuilder("""
                public static Node MakeNode(int n) => new Node(n, n < 4 ? null : MakeNode(n / 2));
                public static Cell MakeCell(int n) => new Cell(n, n < 3 ? new Err<int>(n) : new Ok<Cell>(MakeCell(n / 2)));
                public static Option<Node> MakeOption(int n) => n % 3 == 0 ? new None() : new Some<Node>(MakeNode(n));

                public static Shape MakeShape(int n)
                {
                    if (n % 3 == 0) { return n; }
                    if (n % 3 == 1) { return MakeNode(n); }
                    return new Pair(MakeNode(n), n);
                }


            """);
        if (clearsMovedPlaces)
        {
            text.Append("    public static T Moved<T>(ref T place) { T value = place; place = default!; return value; }\n");
            text.Append("    public static bool Clear<T>(ref T place) { place = default!; return true; }\n\n");
        }

        for (int i = 0; i < Contents.Length; i++)
        {
            text.Append($"    public static int Use{i}({Contents[i].Type} value) => {Number(Contents[i], "value")};\n");
        }

        foreach (var (i, type, cases) in _outcomes)
        {
            Case first = cases[0], second = cases[1];
            string Made(Case c) => c.Content is { } content ? $"new {c.Type}({content.New("k")})" : $"new {c.Type}()";
            string shown = string.Concat(cases.Select((c, j) => $"{c.Type} c{j} => {(c.Content is { } content ? Number(content, $"c{j}.{c.Member}") + $" * 3 + {j}" : "-5")}, "));
            text.Append($$"""

                    public static {{type}} Make{{i}}(int n)
                    {
                        int k = n & 15;
                        if (n % 3 == 0) { return {{Made(second)}}; }
                        return {{Made(first)}};
                    }

                    public static {{type}} MakeFirst{{i}}(int n) { int k = n & 15; return {{Made(first)}}; }
                    public static int Look{{i}}(in {{type}} result) => result switch { {{shown}}};
                    public static int UseOutcome{{i}}({{type}} result) => Look{{i}}(in result);
                    public static {{type}} Same{{i}}({{type}} result) { if (result.{{second.Test}}) { return result; } if (result is {{first.Type}} first) { {{(first.Moves ? Change(first.Content!, "first.Value", "1") : "")}} return first; } return Make{{i}}(1); }
                    public static {{first.Content!.Type}} Take{{i}}(ref {{type}} result, int n) { if (result.{{second.Test}}) { result = MakeFirst{{i}}(n); } {{first.Content.Type}} value = {{Moving("result", first.Moves)}}.Unwrap(); result = Make{{i}}(n + 1); return value; }
                    public static bool TryMake{{i}}(int n, out {{type}} result) { result = Make{{i}}(n); return result.{{first.Test}}; }
                    public static void Exchange{{i}}(ref {{type}} a, ref {{type}} b) { var c = {{Moving("a")}}; a = {{Moving("b")}}; b = c; }

                    public static void Change{{i}}(ref {{type}} result, int n)
                    {
                        if (n % 4 == 0) { result = Make{{i}}(n); return; }
                {{string.Concat(cases.Where(c => c.Moves).Select((c, j) => $"        if (result is {c.Type} c{j}) {{ {Change(c.Content!, $"c{j}.{c.Member}", "(n & 7)")} }}\n"))}}    }

                """);
        }

        return text.Append('\n').ToString();
    }

    private void WriteShelf()
    {
        Line("sealed class Shelf");
        Line("{");
        _indent = 1;
        foreach (var (i, type, _) in _outcomes)
        {
            Line($"public {type} Field{i};");
            Line($"public {type} Property{i} {{ get; set; }}");
            Line($"private readonly {type} _fixed{i};");
        }

        Line($"public Shelf({string.Join(", ", _outcomes.Select(o => $"{o.Type} r{o.Index}"))}, int n)");
        Line("{");
        foreach (var (i, _, _) in _outcomes)
        {
            Line($"    if (n % {i + 2} == 0) {{ Field{i} = r{i}; Property{i} = Program.Make{i}(n); }} else {{ Field{i} = Program.Make{i}(n + 1); Property{i} = r{i}; }}");
            Line($"    _fixed{i} = Program.Make{i}(n + 2);");
        }

        Line("}");
        Line($"public int Fixed() => {string.Join(" + ", _outcomes.Select(o => $"Program.Look{o.Index}(in _fixed{o.Index})"))};");
        foreach (var (i, type, _) in _outcomes)
        {
            Line($"public {type} Exchange{i}({type} result) {{ var old = Field{i}; Field{i} = result; return old; }}");
            _variables.Add((type, "Field" + i));
            _references.Add("Field" + i);
            _readOnly.Add((type, "Property" + i));
        }

        Line("public void Step(int n)");
        Line("{");
        _indent = 2;
        Block(4, 2);
        Restore(_references);
        _indent = 1;
        Line("}");
        _indent = 0;
        Line("}");
        Line("");
        Reset();
    }

    private void WriteMethod(int index)
    {
        var result = Pick(_outcomes);
        (string, Outcome)[] parameters = [.. Enumerable.Range(0, _random.Next(1, 4)).Select(_ => (Pick("", "", "ref ", "in "), Pick(_outcomes)))];
        _indent = 1;
        Line($"static {result.Type} M{index}({string.Concat(parameters.Select((p, i) => $"{p.Item1}{p.Item2.Type} p{i}, "))}int n)");
        Line("{");
        _indent = 2;
        for (int i = 0; i < parameters.Length; i++)
        {
            (parameters[i].Item1 == "in " ? _readOnly : _variables).Add((parameters[i].Item2.Type, "p" + i));
            if (parameters[i].Item1 == "ref ")
            {
                _references.Add("p" + i);
            }
        }

        Block(_random.Next(4, 8), 3, () =>
        {
            Restore(_references);
            _keepsReferences = true;
            EarlyReturn(result);
            Line($"return {Value(result)};");
        });
        _indent = 1;
        Line("}");
        Line("");
        Reset();
        _methods.Add(new Method("M" + index, result, parameters));
    }

    /// <summary>Gives a local result back as it is, or the variable of a pattern.</summary>
    private void EarlyReturn(Outcome result)
    {
        if (Find(t => t == result.Type, CanMove) is not { } place)
        {
            return;
        }

        var (wanted, other) = _random.Next(2) == 0 ? (result.Cases[0], result.Cases[1]) : (result.Cases[1], result.Cases[0]);
        if (_random.Next(2) == 0)
        {
            Line($"if ({place.Path}.{wanted.Test}) {{ return {Moving(place.Path)}; }}"); // Moved only on the way out.
            return;
        }

        string name = NewName();
        string change = wanted.Moves ? Change(wanted.Content!, $"{name}.{wanted.Member}", Small()) + " " : "";
        Line($"if ({place.Path} is {wanted.Type} {name}{(wanted.Moves ? Cleared(place.Path) : "")}) {{ {change}return {name}; }}");
        if (other.Moves)
        {
            Line($"if ({place.Path} is {other.Type}) {{ return {Moving(place.Path)}; }}");
        }
    }

    private void WriteMain()
    {
        _indent = 1;
        Line("static int Main()");
        Line("{");
        _indent = 2;
        Line("int n = 1;");
        Line($"var shelf = new Shelf({string.Join(", ", _outcomes.Select(o => $"Make{o.Index}({o.Index + 3})"))}, {_random.Next(1, 9)});");
        foreach (var outcome in _outcomes)
        {
            _variables.Add((outcome.Type, "shelf.Field" + outcome.Index));
            _readOnly.Add((outcome.Type, "shelf.Property" + outcome.Index));
            Declare(outcome.Type);
        }

        _callsMethods = true;
        Block(30, 3, () =>
        {
            Restore(_moved.Where(m => IsPart(m, "shelf") || _random.Next(2) == 0));
            foreach (var (type, path) in _variables.Where(v => CanRead(v.Path)).ToArray())
            {
                Line($"Console.WriteLine($\"{path} {{{Read(type, path)}}}\");");
            }
        });
        Line("Console.WriteLine($\"{n} {shelf.Fixed()}\");");
        Line("return 0;");
        _indent = 1;
        Line("}");
        Reset();
    }

    private void Reset()
    {
        _variables.Clear();
        _readOnly.Clear();
        _changing.Clear();
        _loans.Clear();
        _moved.Clear();
        _references.Clear();
        _keepsReferences = false;
        _callsMethods = false;
        _indent = 0;
    }

    // --- Statements ---

    /// <summary>Statements with their own scope.</summary>
    /// <param name="last">Writes the end of the block, where its variables are still there.</param>
    private void Block(int count, int depth, Action? last = null)
    {
        int variables = _variables.Count;
        for (int i = 0; i < count; i++)
        {
            Statement(depth);
        }

        last?.Invoke();
        foreach (var (_, path) in _variables.Skip(variables))
        {
            _moved.RemoveWhere(m => IsPart(m, path));
        }

        _variables.RemoveRange(variables, _variables.Count - variables);
    }

    private void Statement(int depth)
    {
        switch (_random.Next(depth > 0 ? 30 : 15))
        {
            case 0 or 1:
                Declare(_random.Next(3) switch { 0 => Pick(Contents).Type, 1 => Pick(MovingCases()).Type, _ => Pick(_outcomes).Type });
                break;
            case 2 or 3 or 4:
                Assign();
                break;
            case 5:
                UseByValue();
                break;
            case 6:
                ChangeByReference();
                break;
            case 7:
                if (Find(t => FindOutcome(t) != null || FindCase(t) != null, CanRead, isRead: true) is { } read)
                {
                    Line($"{Count} += {Read(read.Type, read.Path)};");
                }

                break;
            case 8:
                TestOnly();
                break;
            case 9:
                TakeInCondition();
                break;
            case 10 or 11:
                UseVariable();
                break;
            case 12 or 13:
                CallMethod();
                break;
            case 14:
                UseShelf();
                break;
            case 15 or 16 or 17 or 18 or 19 or 20:
                IfPattern(depth);
                break;
            case 21 or 22 or 23 or 24:
                Unwrapped(depth);
                break;
            case 25 or 26:
                Switch(depth);
                break;
            case 27:
                WhilePattern();
                break;
            case 28:
                Loop(depth);
                break;
            default:
                Branches($"if ({Count} % {_random.Next(2, 4)} == 0)", () => Block(2, depth - 1), () => Block(1, depth - 1));
                break;
        }
    }

    private void Declare(string type)
    {
        string name = NewName();
        Line($"{type} {name} = {Value(type)};");
        _variables.Add((type, name));
    }

    /// <summary>A place gets a new value, which can come from the place itself.</summary>
    private void Assign()
    {
        var targets = _variables.Where(v => CanAssign(v.Path)).ToArray();
        var empty = targets.Where(v => _moved.Contains(v.Path)).ToArray();
        if (targets.Length == 0)
        {
            return;
        }

        var (type, path) = Pick(empty.Length > 0 && _random.Next(2) == 0 ? empty : targets);
        Line($"{path} = {Value(type)};");
        _moved.Remove(path);
    }

    private void UseByValue()
    {
        if (_random.Next(2) == 0)
        {
            var outcome = Pick(_outcomes);
            Line($"{Count} += Program.UseOutcome{outcome.Index}({Value(outcome)});");
            return;
        }

        var content = Pick(Contents);
        Line($"{Count} += {Used(content, Value(content))};");
    }

    private void ChangeByReference()
    {
        if (Find(t => FindOutcome(t) != null, CanChange) is not { } place)
        {
            return;
        }

        var outcome = FindOutcome(place.Type)!;
        int i = outcome.Index;
        switch (_random.Next(5))
        {
            case 0:
                Line($"Program.Change{i}(ref {place.Path}, {Small()});");
                break;
            case 1:
                Line($"if (Program.TryMake{i}({Count}, out {place.Path})) {{ {Count}++; }}");
                break;
            case 2:
                string name = NewName();
                Line($"{outcome.Cases[0].Content!.Type} {name} = Program.Take{i}(ref {place.Path}, {Small()});");
                _variables.Add((outcome.Cases[0].Content!.Type, name));
                break;
            case 3:
                name = NewName();
                Line($"{{ ref {place.Type} {name} = ref {place.Path}; Program.Change{i}(ref {name}, {Small()}); {Pick("", $"{name} = Program.Make{i}({Small()}); ")}{Count} += Program.Look{i}(in {name}); }}");
                break;
            default:
                if (_variables.Where(v => v.Type == place.Type && v.Path != place.Path && CanChange(v.Path)).ToArray() is { Length: > 0 } others)
                {
                    Line($"Program.Exchange{i}(ref {place.Path}, ref {Pick(others).Path});");
                }

                break;
        }
    }

    private void TestOnly()
    {
        if (Find(t => FindOutcome(t) != null, CanRead, isRead: true) is { } place)
        {
            var tested = Pick(FindOutcome(place.Type)!.Cases);
            Line($"{Count} += {place.Path}{Pick($".{tested.Test}", $" is {tested.Type}", $" is not {tested.Type}")} ? {Small()} : 1;");
        }
    }

    /// <summary>The second condition takes the result, so it is gone on some ways.</summary>
    private void TakeInCondition()
    {
        if (Find(t => FindOutcome(t) != null, CanMove) is not { } place)
        {
            return;
        }

        var taken = Pick(FindOutcome(place.Type)!.Cases.Where(c => c.Content != null).ToArray());
        Line($"if ({place.Path}.{taken.Test} && {Used(taken.Content!, $"{Moving(place.Path, taken.Moves)}.{taken.Unwrap}")} % 2 == 0) {{ {Count}++; }}");
        if (taken.Moves)
        {
            _moved.Add(place.Path);
        }
    }

    /// <summary>Changes objects through a variable of a pattern or of a case.</summary>
    private void UseVariable()
    {
        (string Type, string Path)[] places = [.. _changing.Where(c => CanRead(c.Path)), .. _variables.Where(v => FindCase(v.Type) != null && CanChange(v.Path))];
        if (places.Length > 0)
        {
            var (type, path) = Pick(places);
            var changed = FindCase(type)!;
            Line(Change(changed.Content!, $"{path}.{changed.Member}", Small()));
        }
    }

    private void CallMethod()
    {
        if (!_callsMethods)
        {
            return;
        }

        var method = Pick(_methods.ToArray());
        var arguments = new List<string>();
        var used = new List<string>();
        var before = _moved.ToHashSet();
        foreach (var (modifier, type) in method.Parameters)
        {
            // What a reference lends until the call may neither move into a later argument nor be lent again.
            var places = modifier == "in "
                ? [.. _variables, .. _readOnly.Where(r => !r.Path.Contains("Property", StringComparison.Ordinal))]
                : _variables.ToArray();
            places = [.. places.Where(p => p.Type == type.Type && !used.Contains(p.Path) && (modifier == "in " ? CanRead(p.Path) : CanChange(p.Path)))];
            if (modifier == "")
            {
                arguments.Add($"Make{type.Index}({Count})");
            }
            else if (places.Length == 0)
            {
                _moved = before;
                return;
            }
            else
            {
                string path = Pick(places).Path;
                used.Add(path);
                arguments.Add(modifier + path);
            }
        }

        // Only a method without references gets values that move.
        for (int i = 0; used.Count == 0 && i < arguments.Count; i++)
        {
            arguments[i] = Value(method.Parameters[i].Type);
        }

        string name = NewName();
        Line($"{method.Result.Type} {name} = {method.Name}({string.Concat(arguments.Select(a => a + ", "))}{Small()});");
        _variables.Add((method.Result.Type, name));
    }

    private void UseShelf()
    {
        bool isComplete = !_loans.Exists(l => IsPart(l.Path, "shelf")) && !_moved.Any(m => IsPart(m, "shelf"));
        if (!_callsMethods || !isComplete)
        {
            return;
        }

        var outcome = Pick(_outcomes);
        switch (_random.Next(3))
        {
            case 0:
                Line($"shelf.Step({Small()});");
                break;
            case 1:
                Line($"shelf.Property{outcome.Index} = {Value(outcome)};");
                break;
            default:
                string name = NewName();
                Line($"var {name} = shelf.Exchange{outcome.Index}(Make{outcome.Index}({Count}));");
                _variables.Add((outcome.Type, name));
                break;
        }
    }

    // --- Patterns ---
    private void IfPattern(int depth)
    {
        if (Find(t => FindOutcome(t) != null, CanRead, isRead: true) is not { } place)
        {
            return;
        }

        var matched = Pick(FindOutcome(place.Type)!.Cases);
        if (matched.Content == null)
        {
            Branches($"if ({place.Path} is {matched.Type})", () => Block(2, depth - 1), () => Block(1, depth - 1));
            return;
        }

        string name = NewName();
        bool owns = Owns(place.Path, matched);
        Action inside = () => Matched(place.Path, matched, name, owns, depth);
        if (_random.Next(4) == 0)
        {
            Branches($"if ({place.Path} is not {matched.Type} {name})", () => Unassigned(place.Path, !owns && matched.Moves, () => Block(1, depth - 1)), () =>
            {
                Line(owns && clearsMovedPlaces ? $"Program.Clear(ref {place.Path});" : "");
                inside();
            });
            return;
        }

        // The pattern takes the result before the second condition is looked at.
        string condition = _random.Next(3) == 0 ? $" && {Number(matched.Content, $"{name}.{matched.Member}")} % 3 != 0" : "";
        if (condition.Length > 0 && owns)
        {
            Branches($"if ({place.Path} is {matched.Type} {name}{Cleared(place.Path)}{condition})", inside, () =>
            {
                _moved.Add(place.Path);
                Block(1, depth - 1);
            });
            return;
        }

        Branches($"if ({place.Path} is {matched.Type} {name}{(owns ? Cleared(place.Path) : "")}{condition})", inside, () => Block(1, depth - 1));
    }

    /// <summary>
    /// A way that comes before the use of a variable that lends, but does not lead to it. The compiler looks at the order in the source,
    /// so an assignment to the result there would make the variable own its case.
    /// </summary>
    private void Unassigned(string path, bool isLent, Action write)
    {
        int loans = _loans.Count;
        if (isLent)
        {
            _loans.Add((path, false));
        }

        write();
        _loans.RemoveRange(loans, _loans.Count - loans);
    }

    /// <summary>Whether the variable of the pattern takes the case. If not, it lends it, or copies it if nothing in it moves.</summary>
    private bool Owns(string path, Case matched) => matched.Moves && _random.Next(2) == 0 && _variables.Exists(v => v.Path == path) && CanMove(path);

    /// <summary>The way on which a pattern matched.</summary>
    private void Matched(string path, Case matched, string name, bool owns, int depth)
    {
        int variables = _variables.Count, readOnly = _readOnly.Count, changing = _changing.Count, loans = _loans.Count;
        if (owns)
        {
            _moved.Add(path);
            _variables.Add((matched.Type, name));
        }
        else if (!matched.Moves)
        {
            _readOnly.Add((matched.Type, name));
        }
        else if (_random.Next(2) == 0 && CanChange(path) && _variables.Exists(v => v.Path == path))
        {
            _loans.Add((path, true));
            _changing.Add((matched.Type, name));
            UseVariable();
        }
        else
        {
            _loans.Add((path, false));
            _readOnly.Add((matched.Type, name));
        }

        Line($"{Count} += {Number(matched.Content!, $"{name}.{matched.Member}")};");
        Block(_random.Next(1, 4), depth - 1, () =>
        {
            // Without this, a variable that nothing moves would only lend.
            if (owns && CanMove(name))
            {
                Take(matched, name);
            }
        });
        _moved.RemoveWhere(m => IsPart(m, name));
        _variables.RemoveRange(variables, _variables.Count - variables);
        _readOnly.RemoveRange(readOnly, _readOnly.Count - readOnly);
        _changing.RemoveRange(changing, _changing.Count - changing);
        _loans.RemoveRange(loans, _loans.Count - loans);
    }

    private void Take(Case matched, string name)
    {
        string content = $"{Moving(name)}.{matched.Member}";
        if (matched.Content!.Part is { } part && _random.Next(3) == 0)
        {
            Line($"{Count} += {Used(Contents.Single(c => c.Type == "Node?"), content + part)};");
        }
        else if (_random.Next(4) == 0)
        {
            Line($"{name} = new {matched.Type}({NewContent(matched.Content)});");
            Line($"{Count} += {Number(matched.Content, $"{name}.{matched.Member}")};");
            return;
        }
        else
        {
            Line($"{Count} += {Used(matched.Content, content)};");
        }

        _moved.Add(name);
    }

    /// <summary>First the test, then the content from Unwrap() or UnwrapErr().</summary>
    private void Unwrapped(int depth)
    {
        if (Find(t => FindOutcome(t) != null, CanMove) is not { } place)
        {
            return;
        }

        var cases = FindOutcome(place.Type)!.Cases;
        var (first, second) = _random.Next(2) == 0 ? (cases[0], cases[1]) : (cases[1], cases[0]);
        Branches($"if ({place.Path}.{first.Test})", () => Unwrap(first), () => Unwrap(second));

        void Unwrap(Case known)
        {
            if (known.Content is not { } content)
            {
                Block(1, depth - 1);
                return;
            }

            string value = $"{Moving(place.Path, known.Moves)}.{known.Unwrap}";
            int variables = _variables.Count;
            if (known.Moves)
            {
                _moved.Add(place.Path);
            }

            if (known.Moves && _random.Next(4) == 0)
            {
                // Unwrapped, and put back in the same statement.
                Line($"{place.Path} = new {known.Type}({value});");
                _moved.Remove(place.Path);
            }
            else if (_random.Next(4) == 0)
            {
                Line($"{Count} += {Used(content, value)};");
            }
            else
            {
                string name = NewName();
                Line($"{content.Type} {name} = {value};");
                if (content.Changes.Length > 0)
                {
                    Line(Change(content, name, Small()));
                }

                Line($"{Count} += {Number(content, name)};");
                _variables.Add((content.Type, name));
            }

            Block(_random.Next(1, 3), depth - 1);
            foreach (var (_, path) in _variables.Skip(variables))
            {
                _moved.RemoveWhere(m => IsPart(m, path));
            }

            _variables.RemoveRange(variables, _variables.Count - variables);
        }
    }

    private void Switch(int depth)
    {
        if (Find(t => FindOutcome(t) != null, CanRead, isRead: true) is not { } place)
        {
            return;
        }

        var before = _moved.ToHashSet();
        var after = _moved.ToHashSet();
        Line($"switch ({place.Path})");
        Line("{");
        _indent++;
        var sections = FindOutcome(place.Type)!.Cases.Select(c => (Case: c, Owns: Owns(place.Path, c))).ToArray();
        for (int i = 0; i < sections.Length; i++)
        {
            var (matched, owns) = sections[i];
            _moved = [.. before];
            string name = NewName();
            Line($"case {matched.Type}{(matched.Content == null ? "" : " " + name)}:");
            Line("{");
            _indent++;
            if (matched.Content == null)
            {
                Block(1, depth - 1); // Always the last one.
            }
            else
            {
                Line(owns && clearsMovedPlaces ? $"Program.Clear(ref {place.Path});" : "");
                Unassigned(place.Path, sections.Skip(i + 1).Any(s => !s.Owns && s.Case.Moves), () => Matched(place.Path, matched, name, owns, depth));
            }

            Line("break;");
            _indent--;
            Line("}");
            after.UnionWith(_moved);
        }

        _indent--;
        Line("}");
        _moved = after;
    }

    /// <summary>Each round takes the case, or replaces the result while the variable still has the old one.</summary>
    private void WhilePattern()
    {
        if (Find(t => FindOutcome(t) is { } outcome && outcome.Cases[0].Moves, CanMove) is not { } place)
        {
            return;
        }

        var outcome = FindOutcome(place.Type)!;
        var matched = outcome.Cases[0];
        string name = NewName(), round = NewName();
        Line($"int {round} = {_random.Next(1, 5)};");
        Line($"while ({round}-- > 0 && {place.Path} is {matched.Type} {name})");
        Line("{");
        Line(_random.Next(3) switch
        {
            0 => $"    {Count} += {Number(matched.Content!, name + ".Value")}; {place.Path} = Program.Make{outcome.Index}({Number(matched.Content!, name + ".Value")});",
            1 => $"    {place.Path} = Program.Make{outcome.Index}({round}); {Change(matched.Content!, name + ".Value", Small())} {Count} += {Number(matched.Content!, name + ".Value")};",
            _ => $"    {place.Path} = new {matched.Type}({Moving(name)}.Value); {Count}++;",
        });
        Line("}");
    }

    private void Loop(int depth)
    {
        var before = _moved.ToHashSet();
        string name = NewName();
        Line($"for (int {name} = 0; {name} < {_random.Next(1, 4)}; {name}++)");
        Line("{");
        _indent++;
        Block(3, depth - 1, () => Restore(_moved.Except(before)));
        _indent--;
        Line("}");
        _moved.UnionWith(before); // For the compiler, there may be no round.
    }

    /// <summary>What one of two ways has moved is moved afterwards.</summary>
    private void Branches(string head, Action first, Action second)
    {
        var before = _moved.ToHashSet();
        Line(head);
        Line("{");
        _indent++;
        first();
        _indent--;
        Line("}");
        var after = _moved;
        _moved = before;
        Line("else");
        Line("{");
        _indent++;
        second();
        _indent--;
        Line("}");
        _moved.UnionWith(after);
    }

    private void Restore(IEnumerable<string> paths)
    {
        foreach (string path in paths.Where(_moved.Contains).ToArray())
        {
            foreach (var (type, _) in _variables.Where(v => v.Path == path).Take(1).ToArray())
            {
                Line($"{path} = {New(type)};");
                _moved.Remove(path);
            }
        }
    }

    // --- Values ---
    private string Value(string type) =>
        FindOutcome(type) is { } outcome ? Value(outcome)
        : FindCase(type) is { } created ? Value(created)
        : Value(Contents.Single(c => c.Type == type));

    private string Value(Outcome outcome, int depth = 2)
    {
        switch (_random.Next(depth > 0 ? 10 : 2))
        {
            case 0:
                return New(outcome.Type);
            case 1 or 2 or 3:
                return TakePlace(outcome.Type) ?? New(outcome.Type);
            case 4:
                return $"Program.Same{outcome.Index}({Value(outcome, depth - 1)})";
            case 5:
                // Moved on one of the two ways. A second pair of brackets would hide the type from the two sides.
                return $"({Count} % 2 == 0 ? {Value(outcome.Cases[0], depth - 1)} : {Value(outcome.Cases[1], depth - 1)})";
            case 6:
                return $"new {outcome.Type}({Value(Pick(outcome.Cases), depth - 1)})";
            case 7:
                return $"({outcome.Type}){Value(Pick(outcome.Cases), depth - 1)}";
            default:
                return Value(Pick(outcome.Cases), depth - 1);
        }
    }

    private string Value(Case created, int depth = 2) =>
        created.Content is not { } content ? $"new {created.Type}()"
        : _random.Next(4) == 0 && created.Moves && TakePlace(created.Type) is { } place ? place
        : $"new {created.Type}({Value(content, depth - 1)})";

    private string Value(Content content, int depth = 2)
    {
        if (depth > 0 && _random.Next(3) == 0 && TakePlace(content.Type) is { } place)
        {
            return place;
        }

        if (depth > 0 && _random.Next(3) == 0 && _outcomes.FirstOrDefault(o => o.Cases[0].Content == content) is { } outcome)
        {
            return $"Program.MakeFirst{outcome.Index}({Small()}).Unwrap()";
        }

        // The content of a case, which takes the case.
        if (depth > 0 && content.Moves && Find(t => FindCase(t)?.Content == content, CanMove) is { } owner)
        {
            _moved.Add(owner.Path);
            return $"{Moving(owner.Path)}.{FindCase(owner.Type)!.Member}";
        }

        return New(content.Type);
    }

    private string? TakePlace(string type)
    {
        if (Find(t => t == type, CanMove) is not { } place)
        {
            return null;
        }

        bool moves = IsMoved(type);
        if (moves)
        {
            _moved.Add(place.Path);
        }

        return Moving(place.Path, moves);
    }

    private string New(string type) =>
        FindOutcome(type) is { } outcome ? $"Program.Make{outcome.Index}({Small()})"
        : FindCase(type) is { } created ? $"new {type}({NewContent(created.Content!)})"
        : NewContent(Contents.Single(c => c.Type == type));

    private string NewContent(Content content) => InProgram(content.New($"({Count} & 15)"));

    private string Used(Content content, string value) => $"Program.Use{Array.IndexOf(Contents, content)}({value})";

    private string Read(string type, string path) =>
        FindOutcome(type) is { } outcome
            ? path.Contains("Property", StringComparison.Ordinal) || _random.Next(3) == 0
                ? $"({string.Concat(outcome.Cases.Where(c => c.Content != null).Select(c => (Case: c, Name: NewName())).Select(c => $"{path} is {c.Case.Type} {c.Name} ? {Number(c.Case.Content!, $"{c.Name}.{c.Case.Member}")} : "))}-9)"
                : $"Program.Look{outcome.Index}(in {path})"
            : FindCase(type) is { } read ? Number(read.Content!, $"{path}.{read.Member}")
            : Number(Contents.Single(c => c.Type == type), path);

    /// <summary>The names of the variables in the patterns of a content are '@' in the table.</summary>
    private string Number(Content content, string path) => content.Number(path).Replace("@", NewName(), StringComparison.Ordinal);

    private string Change(Content content, string path, string number) =>
        InProgram(Pick(content.Changes)(path, number).Replace("@", NewName(), StringComparison.Ordinal));

    /// <summary>The class of the program has the methods that make contents.</summary>
    private static string InProgram(string code)
    {
        foreach (string name in new[] { "Node", "Cell", "Shape", "Option" })
        {
            code = code.Replace($"Make{name}(", $"Program.Make{name}(", StringComparison.Ordinal);
        }

        return code;
    }

    private string Moving(string path, bool moves = true) => moves && clearsMovedPlaces ? $"Program.Moved(ref {path})" : path;

    private string Cleared(string path) => clearsMovedPlaces ? $" && Program.Clear(ref {path})" : "";

    private string Small() => _random.Next(2) == 0 ? $"{_random.Next(1, 9)}" : $"({Count} & 7)";

    // --- Places ---
    private (string Type, string Path)? Find(Func<string, bool> isWanted, Func<string, bool> isAllowed, bool isRead = false)
    {
        (string Type, string Path)[] places = [.. (isRead ? [.. _variables, .. _readOnly] : _variables).Where(p => isWanted(p.Type) && isAllowed(p.Path))];
        return places.Length == 0 ? null : Pick(places);
    }

    private bool CanRead(string path) => !_moved.Contains(path) && !_loans.Exists(l => l.IsExclusive && l.Path == path);

    private bool CanAssign(string path) => !_loans.Exists(l => l.Path == path);

    private bool CanChange(string path) => CanAssign(path) && CanRead(path);

    private bool CanMove(string path) => CanChange(path) && !(_keepsReferences && _references.Contains(path));

    private static bool IsPart(string part, string whole) => part == whole || part.StartsWith(whole + ".", StringComparison.Ordinal);

    private Outcome? FindOutcome(string type) => _outcomes.FirstOrDefault(o => o.Type == type);

    private Case? FindCase(string type) => _outcomes.SelectMany(o => o.Cases).FirstOrDefault(c => c.Content != null && c.Type == type);

    private Case[] MovingCases() => [.. _outcomes.SelectMany(o => o.Cases).Where(c => c.Moves)];

    private bool IsMoved(string type) => FindOutcome(type) != null || (FindCase(type)?.Moves ?? Contents.Single(c => c.Type == type).Moves);

    // --- Text ---
    private string Captured(Action write)
    {
        write();
        string code = _code.ToString();
        _code.Clear();
        return code;
    }

    private void Line(string text)
    {
        if (text.Length > 0)
        {
            _code.Append(' ', _indent * 4).Append(text).Append('\n');
        }
    }

    private string NewName() => $"v{_names++}";

    private T Pick<T>(params T[] items) => items[_random.Next(items.Length)];
}

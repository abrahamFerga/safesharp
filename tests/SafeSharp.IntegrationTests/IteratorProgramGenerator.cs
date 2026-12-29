using System.Text;

namespace SafeSharp.IntegrationTests;

/// <summary>
/// Random programs with iterators over numbers, strings and objects, see ADR-0053. They loop over each other and over collections, open
/// resources, and leave their loops in every way. Spans go along arrays, some of them over all rounds of the loops (ADR-0050). Everything writes what it does, so the output shows the order.
/// </summary>
internal sealed class IteratorProgramGenerator(int seed)
{
    private const string Prelude = """
        using System;
        using System.Collections;
        using System.Collections.Generic;

        sealed class Res : IDisposable { private readonly int _n; public Res(int n) { _n = n; Console.WriteLine($"open {n}"); } public void Dispose() { Console.WriteLine($"close {_n}"); } }
        sealed class Box { public int V; public Box(int v) { V = v; } }
        sealed class Steps { private int _at; private readonly int _end; public Steps(int end) { _end = end; } public int Current => _at * 3; public bool MoveNext() { _at++; Console.WriteLine($"step {_at}"); return _at <= _end; } }
        sealed class Stairs { private readonly int _end; public Stairs(int end) { _end = end; } public Steps GetEnumerator() => new Steps(_end); }
        sealed class Boxes : IEnumerable<Box> { private readonly List<Box> _all = new List<Box>(); public void Add(Box b) { _all.Add(b); } public IEnumerator<Box> GetEnumerator() { Console.WriteLine("boxes"); foreach (var b in _all) { yield return b; } } IEnumerator IEnumerable.GetEnumerator() => GetEnumerator(); }
        struct Pair { public int A; public IEnumerable<int> Both(int n) { A += n; yield return A; A += n; yield return A; } }
        static class Program
        {
            static int Log(string s, int n) { Console.WriteLine($"{s} {n}"); return n; }

        """;

    private readonly Random _random = new(seed);
    private readonly StringBuilder _code = new(Prelude);
    private readonly List<(string Name, string Element, bool TakesSequence, int Bodies)> _iterators = [];
    private readonly List<string> _variables = [];
    private int _names;
    private int _bodies;
    private bool _isIterator;
    private string _element = "int";
    private bool _hasSequence;
    private int _loops;

    public string Generate()
    {
        for (int i = 0; i < 5; i++)
        {
            Method(i, isIterator: true);
        }

        for (int i = 5; i < 9; i++)
        {
            Method(i, isIterator: false);
        }

        _code.Append("    static int Main()\n    {\n");
        for (int i = 5; i < 9; i++)
        {
            for (int n = 0; n < 3; n++)
            {
                _code.Append($"        Log(\"result\", M{i}({n + _random.Next(3)}, new int[] {{ {_random.Next(5)}, {_random.Next(5)} }}));\n");
            }
        }

        _code.Append("        return 0;\n    }\n}\n");
        return _code.ToString();
    }

    private void Method(int index, bool isIterator)
    {
        _isIterator = isIterator;
        _element = isIterator ? Pick("int", "int", "string", "Box") : "int";
        _hasSequence = !isIterator || Chance(50);
        _bodies = 0;
        _loops = 0;
        _variables.Clear();
        _variables.AddRange(["a", "k"]);
        _code.Append(isIterator ? $"    static IEnumerable<{_element}> M{index}(int a{(_hasSequence ? ", IEnumerable<int> s" : "")})\n    {{\n"
            : $"    static int M{index}(int a, IEnumerable<int> s)\n    {{\n");
        _code.Append($"        int k = Log(\"start {index}\", a);\n        var held = new Box(k);\n        var data = new int[] {{ a, k, 5, 2 }};\n");
        if (!isIterator)
        {
            // C# keeps no span across a 'yield return', so only a method can have these for all of its loops.
            _code.Append("        var row = new int[] { k, 7, a, 4, 1 };\n        ReadOnlySpan<int> rest = row;\n        var other = new int[] { a, 3, k };\n        Span<int> open = other;\n");
        }

        Statements(2, _random.Next(3, 6), 1);
        if (isIterator)
        {
            Yield(2, 1);
            _iterators.Add(($"M{index}", _element, _hasSequence, _bodies));
        }

        _code.Append(isIterator ? "        Log(\"end\", k);\n    }\n\n" : "        return k + held.V + data[1] + rest[0] + open[0];\n    }\n\n");
    }

    private void Statements(int depth, int count, int copies)
    {
        int variables = _variables.Count;
        for (int i = 0; i < count; i++)
        {
            Statement(depth, copies);
        }

        _variables.RemoveRange(variables, _variables.Count - variables);
    }

    private void Block(int depth, int copies)
    {
        Line(depth, "{");
        Statements(depth + 1, _random.Next(1, 4), copies);
        Line(depth, "}");
    }

    /// <param name="copies">How often the compiler lowers this statement into one method.</param>
    private void Statement(int depth, int copies)
    {
        switch (_random.Next(depth > 5 ? 5 : 14))
        {
            case 0:
                Line(depth, $"k = k * 3 + {Number()};");
                break;
            case 1:
                string name = NewName();
                Line(depth, $"int {name} = Log(\"{name}\", {Number()});");
                _variables.Add(name);
                break;
            case 2:
                Line(depth, $"held.V += {Number()};");
                break;
            case 3 when _isIterator:
            case 4 when _isIterator:
                Yield(depth, copies);
                break;
            case 3 or 4:
                Line(depth, $"Log(\"k\", k);");
                break;
            case 5:
                Line(depth, $"if ({Condition()})");
                Block(depth, copies);
                if (Chance(40))
                {
                    Line(depth, "else");
                    Block(depth, copies);
                }

                break;
            case 6:
                Line(depth, $"if ({Condition()})");
                Line(depth, "{");
                Line(depth + 1, _loops > 0 && Chance(70) ? Pick("break;", "continue;") : _isIterator ? "yield break;" : $"return Log(\"out\", {Number()});");
                Line(depth, "}");
                break;
            case 7:
                Line(depth, $"using (var {NewName()} = new Res({Number()}))");
                Block(depth, copies);
                break;
            case 8:
                Line(depth, $"using var {NewName()} = new Res({Number()});");
                break;
            case 10:
                Span(depth);
                break;
            case 11 when !_isIterator:
                Line(depth, Pick("rest = rest.Length > 1 ? rest.Slice(1) : row;", "Log(\"rest\", rest[0] + rest.Length);", $"open[0] += {Number()};", "if (open.Length > 1) { open = open.Slice(1); }", "Log(\"open\", open[open.Length - 1] + open.Length);"));
                break;
            case 9:
                string i = NewName();
                Line(depth, $"for (int {i} = 0; {i} < {_random.Next(1, 4)}; {i}++)");
                Loop(depth, copies, i);
                break;
            default:
                ForEach(depth, copies);
                break;
        }
    }

    /// <summary>A span that ends before any 'yield return'.</summary>
    private void Span(int depth)
    {
        string span = NewName();
        string item = NewName();
        Line(depth, "{");
        Line(depth + 1, Chance(30) ? $"Span<int> {span} = stackalloc int[3];" : $"Span<int> {span} = data.AsSpan({_random.Next(3)});");
        Line(depth + 1, $"{span}[1] += {Number()};");
        Line(depth + 1, Pick($"{span}.Sort();", $"{span}.Sort((x, y) => (y & 7) - (x & 7));", $"{span} = {span}.Slice(1);", $"foreach (ref int {item} in {span}) {{ {item} ^= {Number()}; }}"));
        Line(depth + 1, $"foreach (int {item} in {span}) {{ k += {item}; }}");
        Line(depth + 1, $"Log(\"span\", k + {span}[0]);");
        Line(depth, "}");
    }

    private void Loop(int depth, int copies, string variable)
    {
        _variables.Add(variable);
        _loops++;
        Block(depth, copies);
        _loops--;
        _variables.Remove(variable);
    }

    private void ForEach(int depth, int copies)
    {
        string item = NewName();
        var (sequence, element, bodies) = Sequence(0);
        if (copies * bodies > 15)
        {
            (sequence, element, bodies) = ("new int[] { 1, 2 }", "int", 1);
        }

        if (Chance(25))
        {
            Line(depth, $"var {item}s = {sequence};");
            if (sequence.StartsWith('M'))
            {
                Line(depth, $"Log(\"made\", {Number()});");
            }

            sequence = item + "s";
        }

        Line(depth, $"foreach ({(Chance(50) ? "var" : element)} {item} in {sequence})");
        Loop(depth, copies * bodies, element switch { "string" => item + ".Length", "Box" => item + ".V", _ => item });
    }

    private (string Text, string Element, int Bodies) Sequence(int nesting)
    {
        if (_iterators.Count > 0 && nesting < 3 && Chance(60))
        {
            var (name, element, takes, bodies) = _iterators[_random.Next(_iterators.Count)];
            if (!takes)
            {
                return ($"{name}({Number()})", element, bodies);
            }

            var inner = Numbers(nesting + 1);
            return ($"{name}({Number()}, {inner.Text})", element, bodies * inner.Bodies);
        }

        return _random.Next(4) switch
        {
            0 when _hasSequence => ("s", "int", 1), // Unknown here, and at most a few where it is known.
            1 when nesting == 0 => ($"new Stairs({_random.Next(4)})", "int", 1),
            2 when nesting == 0 => ($"new Boxes {{ new Box({Number()}), new Box({Number()}) }}", "Box", 1),
            3 => ($"new Pair {{ A = {Number()} }}.Both({_random.Next(3)})", "int", 2),
            _ => ($"new List<int> {{ {_random.Next(9)}, {_random.Next(9)} }}", "int", 1),
        };
    }

    private (string Text, int Bodies) Numbers(int nesting)
    {
        while (true)
        {
            var (text, element, bodies) = Sequence(nesting);
            if (element == "int")
            {
                return (text, bodies);
            }
        }
    }

    private void Yield(int depth, int copies)
    {
        _bodies += copies;
        Line(depth, $"yield return {_element switch
        {
            "string" => $"$\"t{{{Number()}}}\"",
            "Box" => Chance(50) ? "held" : $"new Box({Number()})",
            _ => Number(),
        }};");
    }

    private string Number() => _random.Next(4) switch
    {
        0 => _random.Next(10).ToString(System.Globalization.CultureInfo.InvariantCulture),
        1 => $"({Variable()} + {_random.Next(5)})",
        2 => $"({Variable()} ^ {Variable()})",
        _ => Variable(),
    };

    private string Condition() => $"({Variable()} & {_random.Next(1, 4)}) {Pick("==", "!=")} {_random.Next(3)}";

    private string Variable() => _variables[_random.Next(_variables.Count)];

    private string NewName() => $"v{_names++}";

    private bool Chance(int percent) => _random.Next(100) < percent;

    private string Pick(params string[] all) => all[_random.Next(all.Length)];

    private void Line(int depth, string text) => _code.Append(' ', depth * 4).Append(text).Append('\n');
}

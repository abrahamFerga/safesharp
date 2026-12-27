using System.Text;

namespace SafeSharp.IntegrationTests;

/// <summary>
/// Random programs with patterns in <c>is</c>, <c>switch</c> statements and <c>switch</c> expressions over numbers, chars, enums,
/// strings and unions, see ADR-0039. The generator evaluates its patterns itself at the ends of every range, because the official
/// compiler refuses patterns that nothing can match.
/// </summary>
internal sealed class PatternProgramGenerator(int seed)
{
    private const string Prelude = """
        using System;
        using SafeSharp;

        enum Shade : short { Low = -5, None = 0, Mid = 3, High = 300 }
        readonly struct Point { public Point(int x, long y) { X = x; Y = y; } public int X { get; } public long Y { get; } }
        struct Mark { public char Letter; public bool IsOn; public Shade Shade; public string? Note; }
        readonly struct Nothing { }
        readonly struct Full<T> where T : unmanaged { public Full(T value) { Value = value; } public T Value { get; } }

        union Thing(int, Point, Mark, Shade, Nothing)
        {
            public bool IsNumber => this is int;
            public readonly long Sum() => this switch { int i => i, Point p => p.X + p.Y, Mark m => m.Letter, Shade s => (long)s, Nothing => -1 };
            public void Turn() { if (this is int i) { this = new Point(i, 2L * i); } else if (this is Point p) { this = p.X; } }
        }

        union Perhaps<T>(Full<T>, Nothing) where T : unmanaged
        {
            public T Or(T other) => this is Full<T> full ? full.Value : other;
        }

        union Either<T>(T, long) where T : unmanaged;

        sealed class Cell
        {
            private Thing _first = 1;
            public Thing Second { get; set; } = new Nothing();
            public Thing First { get => _first; set { Second = _first; _first = value; } }
        }

        static class Program
        {
            static Perhaps<T> Hold<T>(T value, bool isFull) where T : unmanaged => isFull ? new Full<T>(value) : new Nothing();
            static Either<T> Left<T>(T value) where T : unmanaged => value;
            static int Side<T>(Either<T> e) where T : unmanaged => e switch { T => 1, long => 2 };
            static Thing Same(in Thing t) => t;
            static string Text(int i) => "t" + i;
            static Result<int, string> Number(Thing t) => t is int i ? new Ok<int>(i) : new Err<string>(Shown(t) + "?");
            static Result<string, Mark> Note(Thing t) => t is not Mark m ? new Ok<string>(Shown(t)) : new Err<Mark>(m);
            static void Give(Thing t, out Thing result) { result = t; }
            static void Exchange(ref Thing a, ref Thing b) { var c = a; a = b; b = c; }
            static string Shown(Thing t) => t switch { int i => $"i{i}", Point p => $"p{p.X},{p.Y}", Mark m => $"m{m.Letter}{m.IsOn}{(int)m.Shade}{m.Note}", Shade s => $"s{(int)s}", _ => "n" };

        """;

    private static readonly (string Name, Int128 Least, Int128 Most)[] Numbers =
    [
        ("sbyte", sbyte.MinValue, sbyte.MaxValue), ("byte", 0, byte.MaxValue), ("short", short.MinValue, short.MaxValue), ("ushort", 0, ushort.MaxValue),
        ("int", int.MinValue, int.MaxValue), ("uint", 0, uint.MaxValue), ("long", long.MinValue, long.MaxValue), ("ulong", 0, ulong.MaxValue),
        ("char", 0, char.MaxValue), ("Shade", short.MinValue, short.MaxValue), ("bool", 0, 1),
    ];

    private static readonly string[] Cases = ["int", "Point", "Mark", "Shade", "Nothing"];

    private readonly Random _random = new(seed);
    private readonly StringBuilder _code = new(Prelude);
    private readonly StringBuilder _main = new();

    public string Generate()
    {
        for (int i = 0; i < 8; i++)
        {
            NumberMethod(i);
        }

        for (int i = 8; i < 11; i++)
        {
            TextMethod(i);
        }

        for (int i = 11; i < 14; i++)
        {
            UnionMethod(i);
        }

        UnionStatements();
        _code.Append("    static int Main()\n    {\n").Append(_main).Append("        return 0;\n    }\n}\n");
        return _code.ToString();
    }

    private void NumberMethod(int index)
    {
        var (type, least, most) = Numbers[_random.Next(Numbers.Length)];
        List<Int128> constants = [least, most, 0, .. Enumerable.Range(0, _random.Next(1, 7)).Select(_ => Near(least, most))];
        List<Int128> points = [.. constants.SelectMany(c => new[] { c - 1, c, c + 1 }).Where(p => p >= least && p <= most).Distinct().Order()];
        Method(index, type, points, p => Literal(type, p), depth => NumberPattern(type, constants, depth));
    }

    private void TextMethod(int index)
    {
        string?[] all = [null, "", "a", "b", "ab", "A", "abc", "\\\"q"];
        List<Int128> points = [.. Enumerable.Range(0, all.Length).Select(i => (Int128)i)];
        Method(index, "string?", points, p => Quoted((int)p), depth => Combined(depth, d => TextPattern()));

        string Quoted(int i) => all[i] is { } text ? $"\"{text}\"" : "null";

        (string, Func<Int128, bool>) TextPattern()
        {
            int i = _random.Next(all.Length - 1);
            return (Quoted(i), p => p == i);
        }
    }

    private void UnionMethod(int index)
    {
        List<Int128> points = [.. Enumerable.Range(0, Cases.Length).Select(i => (Int128)i)];
        Method(index, "Thing", points, p => ThingOf(Cases[(int)p]), depth => UnionPattern(depth));

        (string Text, Func<Int128, bool> Matches) UnionPattern(int depth)
        {
            int i = _random.Next(Cases.Length);
            if (depth == 0 || _random.Next(3) == 0)
            {
                return (Cases[i], p => p == i);
            }

            if (_random.Next(2) == 0)
            {
                var (text, matches) = UnionPattern(0);
                return ($"not {text}", p => !matches(p));
            }

            // C# looks at the contents after a type, so only excluded types can be combined with 'and'.
            var (left, right) = (_random.Next(Cases.Length), UnionPattern(depth - 1));
            return _random.Next(3) == 0
                ? ($"not {Cases[left]} and not {Cases[i]}", p => p != left && p != i)
                : ($"{Cases[left]} or ({right.Text})", p => p == left || right.Matches(p));
        }
    }

    /// <summary>One method that uses the patterns, and calls of it with every interesting value.</summary>
    private void Method(int index, string type, List<Int128> points, Func<Int128, string> literal, Func<int, (string Text, Func<Int128, bool> Matches)> pattern)
    {
        // Patterns that something reaches, one after the other.
        var rest = points.ToHashSet();
        var arms = new List<string>();
        for (int i = 0; i < _random.Next(2, 8) && rest.Count > 0; i++)
        {
            var (text, matches) = pattern(_random.Next(4));
            if (rest.Count(p => matches(p)) is > 0 and var count && count < rest.Count)
            {
                arms.Add(text);
                rest.RemoveWhere(p => matches(p));
            }
        }

        (string Text, Func<Int128, bool> Matches) single;
        do
        {
            single = pattern(3);
        }
        while (!points.Any(p => single.Matches(p)) || points.All(p => single.Matches(p)));

        string body = _random.Next(3) switch
        {
            0 when arms.Count > 0 => $"        switch (Seen(x, ref n))\n        {{\n{string.Concat(Sections(arms))}        }}\n        return n + 1000;\n",
            _ => $"        n += Seen(x, ref n) switch {{ {string.Concat(arms.Select((a, i) => $"{a} => {i} + (n = n * 2), "))}_ => {arms.Count} }};\n        return x is {single.Text} ? n : -n;\n",
        };
        _code.Append($"    static {type} Seen{index}({type} x, ref int n) {{ n++; return x; }}\n");
        _code.Append($"    static int F{index}({type} x)\n    {{\n        int n = 7;\n{body.Replace("Seen(", $"Seen{index}(", StringComparison.Ordinal)}    }}\n\n");
        foreach (var point in points)
        {
            _main.Append($"        Console.Write(F{index}({literal(point)})); Console.Write(' ');\n");
        }

        _main.Append("        Console.WriteLine();\n");
    }

    private IEnumerable<string> Sections(List<string> arms)
    {
        int next = 0;
        int other = _random.Next(arms.Count + 1);
        while (next < arms.Count)
        {
            string labels = next == other ? "            default:\n" : "";
            int count = Math.Min(_random.Next(1, 3), arms.Count - next);
            labels += string.Concat(arms.Skip(next).Take(count).Select(a => $"            case {a}:\n"));
            next += count;
            yield return labels + (_random.Next(2) == 0 ? $"                n += {next};\n                break;\n" : $"                return n * {next + 1};\n");
        }
    }

    private (string Text, Func<Int128, bool> Matches) NumberPattern(string type, List<Int128> constants, int depth) => Combined(depth, _ =>
    {
        var bound = constants[_random.Next(constants.Count)];
        string text = Literal(type, bound);
        return (type == "bool" ? 0 : _random.Next(7)) switch
        {
            1 => ($"< {text}", p => p < bound),
            2 => ($"<= {text}", p => p <= bound),
            3 => ($"> {text}", p => p > bound),
            4 => ($">= {text}", p => p >= bound),
            _ => (text, p => p == bound),
        };
    });

    private (string Text, Func<Int128, bool> Matches) Combined(int depth, Func<int, (string Text, Func<Int128, bool> Matches)> simple)
    {
        if (depth == 0)
        {
            return simple(0);
        }

        var left = Combined(depth - 1, simple);
        var right = Combined(_random.Next(depth), simple);
        return _random.Next(5) switch
        {
            0 => ($"not ({left.Text})", p => !left.Matches(p)),
            1 => ($"({left.Text}) and ({right.Text})", p => left.Matches(p) && right.Matches(p)),
            2 => left,
            _ => ($"({left.Text}) or ({right.Text})", p => left.Matches(p) || right.Matches(p)),
        };
    }

    /// <summary>Unions in variables, fields and properties, changed and passed on.</summary>
    private void UnionStatements()
    {
        _main.Append($"        Thing a = {ThingOf(Pick(Cases))}; Thing b = {ThingOf(Pick(Cases))}; var c = new Cell(); var held = Hold(a.Sum(), true); int n = 0;\n");
        for (int i = 0; i < 25; i++)
        {
            _main.Append("        ").Append(_random.Next(14) switch
            {
                0 => $"{Place()} = {ThingOf(Pick(Cases))};",
                1 => $"{Place()} = {Value()};",
                2 => "Exchange(ref a, ref b);",
                3 => $"Give({Value()}, out {Pick("a", "b", "var g" + i)});",
                4 => $"{Pick("a", "b")}.Turn();",
                5 => $"n += {Value()} is {Pick(Cases)} ? {i} : -{i};",
                6 => $"if ({Value()} is int j{i} && j{i} > 2 || n > 5) {{ n++; }}",
                7 => $"if ({Value()} is not Point q{i}) {{ n--; }} else {{ n += q{i}.X; }}",
                8 => $"held = Hold({Value()}.Sum(), {Value()}.IsNumber); n += (int)held.Or(n) % 1000;",
                9 => $"n += Side(Left(n)) + Side(Left((long)n)) + Side(Left({Pick("'x'", "new Point(1, 2)", "Shade.Mid")}));",
                10 => $"n += Number({Value()}) switch {{ Ok<int> ok => ok.Value, Err<string> error => error.Error.Length }};",
                11 => $"var note{i} = Note({Value()}); var same{i} = note{i}; if (n > 3) {{ note{i} = Note(a); }} Console.Write(note{i}.IsOk ? note{i}.Unwrap() : same{i}.IsErr ? same{i}.UnwrapErr().Note ?? \"none\" : \"ok\");",
                12 => $"while ({Value()} is Mark r{i} && n < {i}) {{ n++; r{i}.Note += n; {Pick("a", "b")} = r{i}; }}",
                _ => $"{Place()} = {Value()} switch {{ int k => new Point(k, n), Point p => p.X, Mark m => m.Shade, Shade s => new Mark {{ Letter = 'z', Shade = s }}, Nothing => n }};",
            }).Append(" Console.WriteLine($\"{Shown(a)} {Shown(b)} {Shown(c.First)} {Shown(c.Second)} {n}\");\n");
        }

        string Place() => Pick("a", "b", "c.First", "c.Second");
        string Value() => Pick("a", "b", "c.First", "c.Second", "Same(in a)", "Same(in b)");
    }

    private string ThingOf(string type) => type switch
    {
        "int" => _random.Next(-50, 50).ToString(null, null),
        "Point" => $"new Point({_random.Next(9)}, {_random.NextInt64(long.MaxValue)})",
        "Mark" => $"new Mark {{ Letter = '{(char)_random.Next('a', 'z')}', IsOn = {(_random.Next(2) == 0 ? "true" : "false")}, Shade = Shade.High, Note = {Pick("Text(4)", "null", "\"fixed\"", "Text(5) + Text(6)")} }}",
        "Shade" => "Shade." + Pick("Low", "None", "Mid", "High"),
        _ => "new Nothing()",
    };

    private static string Literal(string type, Int128 value) => type switch
    {
        "char" => $"'\\u{(int)value:x4}'",
        "Shade" => $"(Shade)({value})",
        "bool" => value == 1 ? "true" : "false",
        _ => value == long.MinValue ? "long.MinValue" : value == int.MinValue ? "int.MinValue" : value.ToString(null, null),
    };

    private Int128 Near(Int128 least, Int128 most) => Int128.Clamp(_random.Next(4) switch
    {
        0 => least + _random.Next(4),
        1 => most - _random.Next(4),
        2 => _random.Next(-9, 10),
        _ => _random.NextInt64(long.MinValue, long.MaxValue),
    }, least, most);

    private string Pick(params string[] options) => options[_random.Next(options.Length)];
}

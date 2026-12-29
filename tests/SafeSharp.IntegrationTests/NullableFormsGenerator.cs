using System.Text;

namespace SafeSharp.IntegrationTests;

/// <summary>
/// Random programs with <c>?.</c>, <c>??</c>, <c>??=</c> and patterns on nullable values, strings that can be null and tuples of them, see
/// ADR-0047 and ADR-0048. Members that can be null themselves are behind most of the <c>?.</c>. Every expression is valid C#: the tested
/// values are no constants, no pattern contradicts itself, and only the last arm of a <c>switch</c> has no condition.
/// </summary>
internal sealed class NullableFormsGenerator(int seed)
{
    private const string Prelude = """
        using System;
        using System.Collections.Generic;

        sealed class Holder(int start)
        {
            public int Plain = start;
            public int? Number;
            public double? Real;
            public string? Text;
            public string Name = "n" + start;
            public Holder? Next;
            public int?[] Items = [null, start, null];
            public int?[]? Rest;
            public (int A, int? B) Pair = (start, null);
            public (int A, string? B)? Mark;
            public int? this[int i] => i % 2 == 0 ? null : Plain + i;
            public int? Ask(int v) { Console.Write("a" + v + " "); return v % 2 == 0 ? null : v; }
            public string? Say(int v) { Console.Write("s" + v + " "); return v % 3 == 0 ? null : "x" + v; }
            public int Turn(int v) { Number = Number is { } n ? null : v; return Plain++; }
        }

        static class Program
        {
            static int Show(int v) { Console.Write(v + " "); return v; }
            static int? Maybe(int v) { Console.Write("m" + v + " "); return v % 2 == 0 ? null : v; }
            static string? Word(int v) { Console.Write("w" + v + " "); return v % 2 == 0 ? null : "ab"[..(v & 1)] + v; }

            static Holder? Find(int v) { Console.Write("f" + v + " "); return v % 2 == 0 ? null : new Holder(v) { Number = v > 2 ? v : null, Next = v == 3 ? new Holder(9) : null }; }
            static Holder? Keep(Holder? h) => h is var all ? all : null;
            static Holder? Pass(Holder? h) { switch (h) { case var all: return all; } }

            static void Print(in Holder h) => Console.WriteLine($"{h.Plain}|{h.Number}|{h.Real > 1}|{h.Text}|{h.Items[0]},{h.Items[1]},{h.Items[2]}|{h.Rest?.Length}|{h.Pair.A},{h.Pair.B}|{h.Mark?.A},{h.Mark?.B}");

            static void Main()
            {
                var g = new Holder(1) { Next = new Holder(2) { Number = 5, Text = "far", Rest = [4, null] } };
                Holder? h = new Holder(6) { Next = new Holder(7) { Number = 8 }, Rest = [null, 9], Text = "hat" };
                Holder? none = Show(1) == 2 ? new Holder(3) : null;
                int i = 3; int? p = null; int? q = 4; double? d = double.NaN; string? s = null; string? t = "tea"; (int A, int? B) u = (2, null); (int A, int? B)? w = null; List<int?> l = [null, 6];

        """;

    private readonly Random _random = new(seed);
    private readonly StringBuilder _code = new(Prelude);
    private int _names;

    public string Generate()
    {
        for (int i = 0; i < 24; i++)
        {
            _code.Append("        ").AppendLine(Statement());
            if (i % 6 == 5)
            {
                _code.AppendLine("""        Console.WriteLine($"{i}|{p}|{q}|{d > 0}|{s}|{t}|{u.A},{u.B}|{w?.A},{w?.B}|{l[0]},{l[1]}"); Print(in g); if (h != null) { Print(in h); }""");
            }
        }

        return _code.Append("    }\n}\n").ToString();
    }

    private string Pick(params ReadOnlySpan<string> choices) => choices[_random.Next(choices.Length)];

    private string Name() => $"v{_names++}";

    private string Statement() => _random.Next(16) switch
    {
        0 => $"i = {Whole(3)};",
        1 => $"p = {Nullable(3)};",
        2 => $"q = {Nullable(3)};",
        3 => $"s = {Text(3)};",
        4 => $"t = {Text(3)};",
        5 => $"{Place()} ??= {Nullable(2)};",
        6 => $"{Pick("s", "t", "g.Text")} ??= {Text(2)};",
        7 => $"u = ({Whole(2)}, {Nullable(2)});",
        8 => $"w = {Condition(1)} ? ({Whole(1)}, {Nullable(1)}) : null;",
        9 => $"d = {Real()};",
        10 => $"g.Mark = {Condition(1)} ? ({Whole(1)}, {Text(1)}) : null;",
        11 => $"switch ({Nullable(2)}) {{ case {NullablePattern(out string? found)} when {Condition(1)}: Console.Write(\"one\"); Console.Write({found ?? "i"}); break; case null: Console.Write(\"two \"); break; case {{ }} {Named(out string rest)}: i = {rest}; break; }}",
        12 => $"if ({Condition(3)}) {{ Console.Write(\"yes \"); }} else {{ Console.Write(\"no \"); }}",
        13 => $"if ({Pick("Find(NUMBER)", "Keep(Find(NUMBER))", "Pass(Find(NUMBER))").Replace("NUMBER", $"{Whole(1)} & 3", StringComparison.Ordinal)} is var {Named(out string made)} && {made} {Pick("!= null", "is { Plain: > 0 }", "is not null")}) {{ {made}.Plain += {Whole(1)}; Console.Write({made}.Next?.Plain ?? {made}.Plain); }} else {{ Console.Write(\"none \"); }}",
        14 => $"if ({Pick("h", "none", "g.Next", "Find(i & 3)")} is var {Named(out string any)}) {{ Console.Write({any} is null ? \"null \" : {any}.Name); Console.Write({any}?.Number ?? {Whole(1)}); }}",
        _ => $"Console.WriteLine($\"{{{Nullable(2)}}} {{{Text(2)}}}\");",
    };

    private string Named(out string name) => name = Name();

    private string Place() => Pick("p", "q", "u.B", "l[0]", "l[^1]", "g.Number", "g.Items[2]", "g.Items[^3]", "g.Pair.B");

    private string Real() => Pick("null", "h?.Real", "h?.Next?.Real ?? d", "none?.Real ?? 2.5", "d ?? h?.Real", "d is > 1 and var r ? r : 0.5", "double.NaN", "i", "-1.5").Replace("var r ? r", $"var {Named(out string name)} ? {name}", StringComparison.Ordinal);

    private string Whole(int depth) => depth == 0 ? Pick("i", "u.A", "g.Plain", "2", "g.Pair.A") : _random.Next(10) switch
    {
        0 => $"Show({Whole(depth - 1)} & 7)",
        1 or 2 => $"({Nullable(depth - 1)} ?? {Whole(depth - 1)})",
        3 => $"({Text(depth - 1)}?.Length ?? {Whole(depth - 1)})",
        4 => $"({Pick("h", "none", "g.Next", "h?.Next", "none?.Next")}?.{Pick("Plain", "Turn(i & 3)", "Name.Length", "Pair.A")} ?? {Whole(depth - 1)})",
        5 => $"({Condition(depth - 1)} ? {Whole(depth - 1)} : {Whole(depth - 1)})",
        6 => $"({Nullable(depth - 1)} is {ValuePattern(out string found)} ? {found} : {Whole(depth - 1)})",
        7 => $"({Nullable(depth - 1)} switch {{ {ValuePattern(out string found)} when {Condition(0)} => {found}, null => {Whole(depth - 1)}, _ => {Whole(0)} }})",
        8 => $"({Pick("h", "none", "g.Next")} is var {Named(out string all)} && {all} {Pick("!= null", "is { Plain: > 1 }", "is not null")} ? {all}.Plain : {Whole(depth - 1)})",
        _ => Whole(depth - 1),
    };

    private string Nullable(int depth) => depth == 0 ? Pick("p", "q", "u.B", "h?.Number", "g.Next?.Number", "h?.Next?.Number", "none?.Number", "g.Number", "w?.B", "w?.A", "l[0]", "h?.Pair.B") : _random.Next(13) switch
    {
        0 => $"Maybe({Whole(depth - 1)} & 7)",
        1 or 2 => $"({Nullable(depth - 1)} ?? {Nullable(depth - 1)})",
        3 or 4 => $"({Pick("h", "none", "g.Next", "h?.Next", "none?.Next")}?.{Pick("Number", "Ask(i & 3)", "Pair.B", "Items[1]", "Rest?[1]", "Mark?.A", "Next?.Number")} ?? {Nullable(depth - 1)})",
        5 => $"h?[{Whole(depth - 1)} & 3]",
        6 => $"{Text(depth - 1)}?.Length",
        7 => $"({Nullable(depth - 1)} + {Whole(depth - 1)})",
        8 => $"({Condition(depth - 1)} ? {Nullable(depth - 1)} : null)",
        9 => $"({Nullable(depth - 1)} is var {Named(out string all)} && {Condition(0)} ? {all} : {Nullable(depth - 1)})",
        10 => $"(({Whole(depth - 1)}, {Nullable(depth - 1)}) switch {{ (_, var {Named(out string part)}) when {Condition(0)} => {part}, (> 2, _) => {Whole(0)}, _ => null }})",
        11 => $"({Pick("h", "none", "g.Next")} is var {Named(out string holder)} ? {holder}?.{Pick("Number", "Plain", "Next?.Number")} : null)",
        _ => Nullable(depth - 1),
    };

    private string Text(int depth) => depth == 0 ? Pick("s", "t", "h?.Text", "h?.Name", "g.Text", "none?.Text", "h?.Next?.Text", "h?.Mark?.B") : _random.Next(8) switch
    {
        0 => $"Word({Whole(depth - 1)} & 7)",
        1 or 2 => $"({Text(depth - 1)} ?? {Text(depth - 1)})",
        3 => $"({Pick("h", "none", "g.Next", "h?.Next")}?.{Pick("Text", "Say(i & 3)", "Mark?.B", "Name")} ?? {Text(depth - 1)})",
        4 => $"({Text(depth - 1)} switch {{ \"tea\" => \"cup\", var {Named(out string all)} => {all} }})",
        5 => $"({Text(depth - 1)} is {{ Length: > 1 }} {Named(out string found)} ? {found} : {Text(depth - 1)})",
        6 => $"({Text(depth - 1)} is var {Named(out string any)} && {Condition(0)} ? {any} : null)",
        _ => Text(depth - 1),
    };

    private string Condition(int depth) => depth == 0 ? Pick("p is null", "q > 2", "i > 2", "s is null", "t?.Length > 2", "h?.Number is null", "u.B is { }", "d is > 1", "d is not > 1") : _random.Next(8) switch
    {
        0 => $"({Nullable(depth - 1)} {Pick("==", "!=", "<", ">=")} {Nullable(depth - 1)})",
        1 => $"({Condition(depth - 1)} {Pick("&&", "||", "^")} {Condition(depth - 1)})",
        2 => $"({Nullable(depth - 1)} is {NullablePattern(out _)})",
        3 => $"({Text(depth - 1)} is {Pick("null", "not null", "\"tea\" or null", "{ Length: > 2 }", "['x', ..]")})",
        4 => $"(u is ({Pick("_", "> 1", "2 or 3")}, {Pick("null", "not null", "> 1 and < 6", "_")}))",
        5 => $"(w is {Pick("null", "(_, null)", "{ A: > 1 }", "not (> 1, _)", "{ } and (2, _)")})",
        6 => $"(h?.Mark is {Pick("null", "(_, null)", "(> 1, { })", "not null")})",
        _ => Condition(depth - 1),
    };

    /// <summary>A pattern that gives the value to a variable, so it does not match null.</summary>
    private string ValuePattern(out string found)
    {
        found = Name();
        return Pick("{ } x", "int x", "{ } and var x", "int and var x", "> 0 and var x", "not null and int x", "(> 1 and < 9) and var x", "(1 or > 3) and var x").Replace("x", found, StringComparison.Ordinal);
    }

    private string NullablePattern(out string? found)
    {
        found = null;
        return _random.Next(3) == 0 ? ValuePattern(out found) : Pick("null or > 3", "not 5", "1 or 3 or 5", "> 2", "not (null or < 0)", "int and not 4");
    }
}

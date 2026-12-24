using System.Text;

namespace SafeSharp.IntegrationTests;

/// <summary>
/// Random programs with strings in variables, fields and properties, which are joined, cut, compared, replaced and passed on,
/// also by reference in an argument of the same expression, see ADR-0027. The program writes every string after each
/// statement. The last statement can fail.
/// </summary>
internal sealed class TextProgramGenerator(int seed)
{
    private const string Prelude = """
        using System;

        struct Tag
        {
            public string? Text;
            public int Size;
            public string? More { get; set; }
            public Tag(string? text, string? more) { Text = text; More = more; Size = text == null ? -1 : text.Length; }
            public void Turn() { string? old = Text; Text = More; More = old; Size++; }
            public readonly string Shown() => (Text ?? "null") + "/" + More + Size;
            public static Tag operator +(Tag a, Tag b) => new Tag(a.Text + b.More, b.Text);
        }

        struct Two { public Tag One; public Tag Other; }

        sealed class Cell
        {
            public string Text;
            public string Name { get; set; }
            public Cell? Next;
            public string? Maybe;
            public string[] Tags;
            public Tag Tag;
            public Two Two;
            public System.Text.StringBuilder Built = new System.Text.StringBuilder();
            public Cell(string text, string name) { Text = text; Name = name + text; Tags = new[] { text + 1, name }; }
            public string Both { get => Text + Name; set { Name = Text; Text = value; } }
            public string Swap() { string old = Text; Text = Name; Name = old; return old; }
        }

        static class Program
        {
            static string Cut(string s, int start, int length)
            {
                if (start > s.Length) { return "<" + start; }
                return length > s.Length - start ? s.Substring(start) : s.Substring(start, length);
            }

            static string Limit(string s) => s.Length > 120 ? s.Substring(0, 60) + s.Substring(s.Length - 40) : s;

            static void TameAll(ref string[] a) { for (int i = 0; i < a.Length; i++) { Tame(ref a[i]); } }

            static string All(in string?[] a) { string all = ""; foreach (var s in a) { all += s == null ? "null;" : s + ";"; } return all; }

            static Tag Tamed(Tag t) { if (t.Text != null) { t.Text = Limit(t.Text); } if (t.More != null) { t.More = Limit(t.More); } return t; }

            static void TameTags(ref Tag t0, ref Tag t1, ref Two w, ref Cell c0, ref Cell c1, ref Tag[] ts)
            {
                t0 = Tamed(t0); t1 = Tamed(t1); w.One = Tamed(w.One); w.Other = Tamed(w.Other);
                c0.Tag = Tamed(c0.Tag); c1.Two.Other = Tamed(c1.Two.Other); ts[0] = Tamed(ts[0]); ts[1] = Tamed(ts[1]);
            }

            static void ShowTags(in Tag t0, in Tag t1, in Two w, in Cell c0, in Cell c1, in Tag[] ts)
            {
                Show(t0.Shown() + t1.Shown(), w.One.Shown() + w.Other.Shown(), c0.Tag.Shown() + c1.Two.Other.Shown(), ts[0].Shown() + ts[1].Shown(), w.One.Size);
            }

            static Tag Trade(ref Tag place, Tag by) { Tag old = place; place = Tamed(by); return old; }

            static string Hidden(in Tag t) { t.Turn(); return t.Shown(); }

            static string[] Turn(string[] a) { string first = a[0]; a[0] = a[1]; a[1] = first; return a; }

            static void Tame(ref string s) { s = Limit(s); }

            static void Show(string a, string b, string c, string d, int n) { Console.WriteLine($"{a}|{b}|{c}|{d}|{n}"); }

            static string Replace(ref string place, string by) { string old = place; place = Limit(by); return old; }

            static int Fill(string from, out string to) { to = from + from.Length; return to.Length; }

            static string Reverse(string s)
            {
                var letters = new char[s.Length];
                int i = s.Length;
                foreach (char c in s) { letters[--i] = c; }
                return new string(letters);
            }

            static string? Lose(ref string? place, string? by) { string? old = place; place = by; return old; }

            static string? Some(string s) => s.Length % 3 == 0 ? null : Limit(s);

            static string Find(string s, char c)
            {
                string seen = "";
                for (int i = 0; i < s.Length; i++)
                {
                    string next = seen + s[i];
                    if (s[i] == c) { return next + i; }
                    if (i % 3 == 1) { continue; }
                    if (next.Length > 9) { break; }
                    seen = next;
                }

                return seen;
            }

            static string Pick(string s) { switch (s) { case "": return "empty"; case "a": case "b1": return s + s; default: return Cut(s, 1, 3); } }

            static int Main()
            {
                int n = 3;

        """;

    private static readonly string[] Literals = ["\"\"", "\"a\"", "\"b1\"", "\"xyz\"", "\"0\"", "string.Empty", "\"hello, world\""];

    private readonly Random _random = new(seed);
    private readonly StringBuilder _code = new(Prelude);

    /// <summary>What an expression cannot name, because a reference to it, or to a part of it, is passed to a method that is still being called.</summary>
    private readonly List<string> _borrowed = [];

    public string Generate()
    {
        for (int i = 0; i < 4; i++)
        {
            Line($"string s{i} = {Text(1, declared: i)};");
        }

        Line($"string? m0 = {Pick("null", "s0", "Some(s1)")};");
        Line("string? m1 = Some(s2);");
        Line("var c0 = new Cell(s0, \"n\");");
        Line("var c1 = new Cell(s1 + 1, s2);");
        Line("string[] a0 = { s0 + s1, \"x\" };");
        Line("string?[] a1 = { m1, s3 };");
        Line("var t0 = new Tag(s0, m1);");
        Line("Tag t1 = default;");
        Line("var w = new Two { One = t0 };");
        Line("var ts = new Tag[2];");
        Line("var b0 = new System.Text.StringBuilder(s1);");
        int count = _random.Next(15, 40);
        for (int i = 0; i < count; i++)
        {
            Statement();
            Line("Tame(ref s0); Tame(ref s1); Tame(ref s2); Tame(ref s3); Tame(ref c0.Text); Tame(ref c1.Text); c0.Name = Limit(c0.Name); c1.Name = Limit(c1.Name); TameAll(ref a0); TameAll(ref c0.Tags); TameAll(ref c1.Tags); TameTags(ref t0, ref t1, ref w, ref c0, ref c1, ref ts); if (b0.Length > 60) { b0.Remove(20, b0.Length - 30); }");
            Line("Show(s0, s1, s2, s3, n); Show(c0.Text, c0.Name, c1.Text, c1.Name, c0.Both.Length); Show(m0 ?? \"null\", c0.Maybe ?? \"null\", $\"{m1}\", c1.Maybe + m1, m0 == m1 ? 1 : 0); Show(a0[0], a0[1], All(in a1), c0.Tags[0] + c1.Tags[1], a0.Length); ShowTags(in t0, in t1, in w, in c0, in c1, in ts); Show(b0.ToString(), c1.Built.ToString(), \"\", \"\", b0.Length);");
        }

        switch (_random.Next(10))
        {
            case 5:
                Line($"a0[{Pick("2", "-1")}] = {Text(2)};");
                break;
            case 8:
                Line($"b0.{Pick("Remove(1, b0.Length)", "Insert(b0.Length + 1, s0)", "Length = -1", "Append('x', -1)")};");
                break;
            case 7:
                Line($"ts[1].Text = null; s0 = {Text(1)} + ts[1].Text!.Length;");
                break;
            case 6:
                Line($"a1[1] = {MaybeText(1)}; s2 = {Text(1)} + a1[{Pick("1", "2")}]!.Length;");
                break;
            case 0:
                Line($"s0 = {Text(2)} + {Text(1)}.Substring({Pick("-1", "1000")});");
                break;
            case 1:
                Line($"s1 += {Text(2)}.Substring(0, {Pick("-1", "1000")}) + {Text(1)};");
                break;
            case 2:
                Line($"s2 = \"\" + s0 + {Text(2)}[{Pick("-1", "1000")}];");
                break;
            case 3:
                Line($"s3 = {Text(1)} + new string('c', {Pick("-1", "-2147483648")});");
                break;
            case 4:
                Line($"m0 = {MaybeText(2)}; s3 = {Text(1)} + m0!.Length;");
                break;
        }

        Line("return (s0.Length + s1.Length * 3 + s2.Length * 5 + c1.Both.Length * 7) % 100;");
        return _code.Append("    }\n}\n").ToString();
    }

    private void Statement()
    {
        switch (_random.Next(32))
        {
            case 11:
                Line($"{Maybe()} = {MaybeText(2)};");
                break;
            case 12:
                Line($"{Pick("m0", "m1")} = {MaybeText(1)}; if ({Pick("m0 != null", "!string.IsNullOrEmpty(m0)", "m0 is not null && m0.Length > 1")}) {{ {Place()} = m0 + m0.Length; m1 = m0; }} else {{ m0 = {MaybeText(1)}; }}");
                break;
            case 13:
                Line($"{Maybe()} += {Operand(1)};");
                break;
            case 14:
                Line($"while (m1 != null) {{ {Place()} = m1; m1 = m1.Length > 2 ? m1.Substring(2) : null; if (n++ > 40) {{ break; }} }}");
                break;
            case 15:
                Line($"switch ({Pick(Maybe(), $"Some({Text(1)})")}) {{ case null: {Maybe()} = {MaybeText(1)}; break; case \"\": n = 2; break; default: {Place()} = {Text(1)}; break; }}");
                break;
            case 27:
                Line($"b0.Append({Text(2)}).Append({Pick("n", "'q'", "n > 3", "-7L")}).{Pick("AppendLine()", "Append(m0)", "Insert(0, m1)", "AppendLine(s2)")};");
                break;
            case 28:
                Line($"b0.Append($\"{{{MaybeText(1)}}}<{{b0.Length}}>{{{Text(1)}}}{{b0.Length}}\"){Pick("", ".Append('.')", ".AppendLine($\"{n}\")")};");
                break;
            case 29:
                Line($"{Place()} = b0.ToString(){Pick("", " + b0.Length", ".Substring(0, b0.Length > 2 ? 2 : 0)")}; {Pick("b0.Clear();", "b0.Length = n + 3;", "b0.Length /= 2;", "b0 = new System.Text.StringBuilder(" + Text(1) + ");")}");
                break;
            case 30:
                Line($"if (b0.Length > {_random.Next(1, 6)}) {{ b0[{Pick("0", "b0.Length - 1")}] = {Pick("b0[b0.Length / 2]", "'z'", "(char)('a' + b0.Length % 9)")}; b0.Remove(b0.Length - 1, 1).Insert(1, {Text(1)}); }}");
                break;
            case 31:
                Line($"c1.Built = new System.Text.StringBuilder(b0.ToString()); c1.Built.Append($\"{{c1.Built.Length}}{{{Text(1)}}}\");");
                break;
            case 21:
                Line($"{TagPlace()} = {TagText(2)};");
                break;
            case 22:
                Line($"{TagPlace()} += {TagText(1)};");
                break;
            case 23:
                Line($"{{ Two copy = w; copy.One.Text = {MaybeText(1)}; copy.Other.Turn(); w = {Pick("copy", "new Two { One = copy.Other }", "w", "c1.Two")}; c1.Two = copy; }}");
                break;
            case 24:
                Line($"foreach (var t in {Pick("ts", $"new[] {{ {TagText(1)}, t0 }}")}) {{ if (t.Size > {_random.Next(0, 9)}) {{ {Pick("break", "continue")}; }} {Pick("t1", "w.One", "c0.Tag")} = t; }}");
                break;
            case 25:
                Line($"{TagPlace()}.Turn(); {Place()} = {TagText(1)}.Shown() + Hidden({Pick("in t0", "in c0.Tag", "in w.Other", "in ts[1]")});");
                break;
            case 26:
                Line($"if (t0.Text != null) {{ {Place()} = t0.Text; t0.Text = {MaybeText(1)}; }} {{ Tag kept = {TagPlace()} = {TagText(1)}; ts = new[] {{ kept, {TagText(1)} }}; }}");
                break;
            case 16:
                Line($"a0 = new[] {{ {Text(2)}, {Text(1)} }};");
                break;
            case 17:
                Line($"a1 = new string?[] {{ {MaybeText(2)}, {MaybeText(1)} }};");
                break;
            case 18:
                Line($"foreach (string t in {Pick("a0", "c0.Tags", $"new[] {{ {Text(1)}, {Text(2)} }}")}) {{ if (t.Length > {_random.Next(1, 20)}) {{ {Pick("break", "continue")}; }} {Pick("s0", "s1", "s2", "s3")} = t; }}");
                break;
            case 19:
                Line($"a0 = Turn(new string[] {{ {Text(1)}, {Text(2)} }}); c1.Tags = Turn(new[] {{ {Text(1)}, a0[1] }});");
                break;
            case 20:
                Line($"{{ var room = new string?[{_random.Next(2, 5)}]; room[1] = {MaybeText(1)}; {Place()} = All(in room); string? held = room[1]; if (held != null) {{ {Place()} = held; }} }}");
                break;
            case 0:
                Line($"{Place()} += {Operand(2)};");
                break;
            case 1:
                Line($"{Place()} = {Place()} = {Text(2)};");
                break;
            case 2:
                Line($"if ({Condition(2)}) {{ string inner = {Text(2)}; {Place()} = inner + inner; }} else {{ n = ({Number(2)}) % 9; }}");
                break;
            case 3:
                Line($"for (int i = 0; i < {_random.Next(1, 5)}; i++) {{ string t = {Text(2)} + i; if (t.Length > {_random.Next(1, 20)}) {{ {Pick("break", "continue")}; }} {Place()} = t; }}");
                break;
            case 4:
                string grown = Place();
                Line($"foreach (char c in {Text(2)}) {{ {grown} += c; {grown} = Limit({grown}); if (c == '1') {{ break; }} }}");
                break;
            case 5:
                Line($"{Pick("c0", "c1")} = new Cell({Text(2)}, {Text(1)}) {{ Name = {Text(1)}, Next = new Cell({Text(1)}, \"\") }};");
                break;
            case 6:
                string filled = $"f{_code.Length}";
                Line($"n += Fill({Text(1)}, out string {filled}); {Place()} = {filled} + n % 7;");
                break;
            case 7:
                Line($"switch ({Text(2)}) {{ case \"a\": {Place()} = {Text(1)}; break; case \"b1\": case \"\": n = 1; break; default: s3 = {Text(2)}; break; }}");
                break;
            case 8:
                Line($"Console.WriteLine({Text(3)}); {Text(2, isStatement: true)};");
                break;
            case 9:
                Line($"_ = {Text(2)};");
                break;
            default:
                Line($"{Place()} = {Text(3)};");
                break;
        }
    }

    /// <param name="declared">The number of variables that exist, and no object if it is not all.</param>
    /// <param name="isStatement">Whether the expression can be a statement.</param>
    private string Text(int depth, int declared = 4, bool isStatement = false)
    {
        string Inner() => Text(depth - 1, declared);
        if (depth == 0 || (!isStatement && _random.Next(4) == 0))
        {
            string literal = Pick(Literals);
            if (_random.Next(4) == 0 || declared == 0)
            {
                return literal;
            }

            string[] places = [.. (declared < 4 ? Enumerable.Range(0, declared).Select(i => $"s{i}") : Places).Where(p => !_borrowed.Contains(p) && !((p.Contains('.') || p.Contains('[')) && _borrowed.Any(b => b[..2] == p[..2])))];
            return places.Length == 0 ? literal : Pick(places);
        }

        switch (_random.Next(isStatement ? 11 : 15))
        {
            case 0:
                return $"Cut({Inner()}, {_random.Next(6)}, {_random.Next(8)})";
            case 1:
                return $"Reverse({Inner()})";
            case 2:
                return $"Find({Inner()}, '{Pick("a", "1", "z")}')";
            case 3:
                return $"Pick({Inner()})";
            case 4:
                return $"string.Concat({Inner()}, {Inner()}{(_random.Next(2) == 0 ? $", {Inner()}" : "")})";
            case 5 when !isStatement && declared == 4 && _borrowed.Count == 0 && _random.Next(2) == 0:
                return $"({Maybe()} ?? {Inner()})";
            case 5:
                return $"new string('{Pick("-", "q")}', {_random.Next(4)})";
            case 6:
                return $"({Inner()}).ToString()";
            case 7 or 8 when declared == 4 && Pick([.. Places.Take(9).Where(p => _borrowed.All(b => b[..2] != p[..2])), ""]) is { Length: > 0 } place:
                _borrowed.Add(place);
                string replaced = $"Replace(ref {place}, {Inner()})";
                _borrowed.RemoveAt(_borrowed.Count - 1);
                return replaced;
            case 9 when declared == 4 && _borrowed.Count == 0:
                return $"{Pick("c0", "c1")}.Swap()";
            case 7 or 8 or 9 or 10:
                return $"Limit({Inner()})";
            case 11:
                return $"$\"[{{{Operand(depth - 1, declared)}}}{Pick("", "-", ", ")}{{{Operand(depth - 1, declared)}}}]\"";
            case 12:
                return $"({(_random.Next(2) == 0 ? Condition(depth - 1, declared) : $"{Inner()}.Length > {_random.Next(9)}")} ? {Inner()} : {Inner()})";
            case 13 when declared == 4 && _borrowed.Count == 0:
                return $"({Place()} = {Inner()})";
            default:
                return $"({Inner()} + {Operand(depth - 1, declared)} + {Operand(depth - 1, declared)})";
        }
    }

    /// <summary>A place that can have null. No expression names one while a reference to it is passed on.</summary>
    private string Maybe() => Pick("m0", "m1", "c0.Maybe", "c1.Maybe", "a1[0]", "a1[n & 1]");

    private string MaybeText(int depth) => _random.Next(7) switch
    {
        0 => "null",
        1 => Text(depth),
        2 => $"Some({Text(depth)})",
        3 => $"({Maybe()} ?? {MaybeText(0)})",
        4 => Lose(depth),
        _ => Maybe(),
    };

    private string TagPlace() => Pick("t0", "t1", "w.One", "w.Other", "c0.Tag", "c1.Two.Other", "ts[0]", "ts[n & 1]");

    /// <summary>A struct with strings. No statement that uses one passes a reference to it, or to a part of it, at the same time.</summary>
    private string TagText(int depth) => _random.Next(depth == 0 ? 2 : 7) switch
    {
        0 => TagPlace(),
        1 => "default(Tag)",
        2 => $"({Condition(depth - 1)} ? {TagText(depth - 1)} : {TagText(depth - 1)})",
        3 => $"({TagText(depth - 1)} + {TagText(depth - 1)})",
        4 => $"Trade(ref {Pick("t0", "t1", "w.One")}, new Tag({Text(depth - 1)}, {Pick("null", "\"b\"")}))",
        5 => $"new Tag {{ Text = {Text(depth - 1)}, Size = {_random.Next(5)} }}",
        _ => $"new Tag({MaybeText(depth - 1)}, {Text(depth - 1)})",
    };

    private string Lose(int depth)
    {
        string lost = Pick("m0", "m1", "a1[1]");
        _borrowed.Add(lost);
        string call = $"Lose(ref {lost}, {Text(depth)})";
        _borrowed.RemoveAt(_borrowed.Count - 1);
        return call;
    }

    private static string[] Places => ["s0", "s1", "s2", "s3", "c0.Text", "c1.Text", "a0[0]", "a0[n & 1]", "c0.Tags[1]", "c0.Name", "c1.Name", "c0.Both", "c1.Both"];

    /// <summary>Something that a statement can assign.</summary>
    private string Place() => Pick(Places);

    /// <summary>An operand of <c>+</c> next to a string, or the content of a hole.</summary>
    private string Operand(int depth, int declared = 4) => _random.Next(5) switch
    {
        0 => $"({Condition(depth, declared)})",
        1 => $"({Number(depth, declared)})",
        2 => Pick("'c'", "7", "-12L", "18446744073709551615UL", "true", "(byte)n", "'\\''"),
        _ => Text(depth, declared),
    };

    private string Number(int depth, int declared = 4) => _random.Next(3) switch
    {
        0 => $"{Text(depth, declared)}.Length",
        1 => "n",
        _ => $"n * {_random.Next(-5, 5)}",
    };

    private string Condition(int depth, int declared = 4) => _random.Next(4) switch
    {
        0 => $"{Text(depth, declared)}.Equals({Text(depth, declared)})",
        1 => $"{Text(depth, declared)} != {Text(depth, declared)}",
        2 => $"{Text(depth, declared)} == {Pick(Literals)}",
        _ => $"string.Equals({Text(depth, declared)}, {Text(depth, declared)})",
    };

    private string Pick(params string[] options) => options[_random.Next(options.Length)];

    private void Line(string line) => _code.Append("        ").Append(line).Append('\n');
}

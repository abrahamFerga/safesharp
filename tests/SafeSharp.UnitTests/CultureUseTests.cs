using SafeSharp.Frontend.Roslyn;

namespace SafeSharp.UnitTests;

/// <summary>What depends on the culture on .NET, and the advice of errors about members of strings, see ADR-0043.</summary>
public class CultureUseTests
{
    [Theory]
    [InlineData("b = s.StartsWith(s);", "'string.StartsWith(string)'")]
    [InlineData("b = s.EndsWith(s);", "'string.EndsWith(string)'")]
    [InlineData("n = s.IndexOf(s, 1, 2);", "'string.IndexOf(string, int, int)'")]
    [InlineData("n = s.LastIndexOf(s);", "'string.LastIndexOf(string)'")]
    [InlineData("n = s.CompareTo(s);", "'string.CompareTo(string?)'")]
    [InlineData("n = string.Compare(s, s, true);", "'string.Compare(string?, string?, bool)'")]
    [InlineData("s = s.ToUpper();", "'string.ToUpper()'")]
    [InlineData("s = s + char.ToLower('a');", "'char.ToLower(char)'")]
    [InlineData("b = s.Equals(s, StringComparison.InvariantCulture);", "'StringComparison.InvariantCulture'")]
    [InlineData("var c = StringComparison.CurrentCultureIgnoreCase; b = s.Equals(s, c);", "'StringComparison.CurrentCultureIgnoreCase'")]
    [InlineData("string[] a = { s }; Array.Sort(a);", "'System.Array.Sort<string>(string[])'")]
    [InlineData("var l = new List<string> { s }; l.Sort();", "'System.Collections.Generic.List<string>.Sort()'")]
    [InlineData("var l = new List<string> { s }; n = l.BinarySearch(s);", "'System.Collections.Generic.List<string>.BinarySearch(string)'")]
    [InlineData("var m = new SortedDictionary<string, int>(); n = m.Count;", "'System.Collections.Generic.SortedDictionary<string, int>'")]
    [InlineData("var m = new SortedSet<string>(); n = m.Count;", "'System.Collections.Generic.SortedSet<string>'")]
    [InlineData("var q = new PriorityQueue<int, string>(); n = q.Count;", "'System.Collections.Generic.PriorityQueue<int, string>'")]
    [InlineData("b = IsLess(s, s);", "'Program.IsLess<string>(string, string)'")]
    [InlineData("n = Box<string>.Compare(s, s);", "'Box<string>.Compare(string, string)'")]
    [InlineData("var x = Box<string>.Make(); n = x.Count;", "'Box<string>.Make()'")]
    [InlineData("s = d.ToString();", "'double.ToString()'")]
    [InlineData("s = d.ToString(\"F2\");", "'double.ToString(string?)'")]
    [InlineData("d = double.Parse(s);", "'double.Parse(string)'")]
    [InlineData("b = float.TryParse(s, out float f);", "'float.TryParse(string?, out float)'")]
    [InlineData("Console.WriteLine(d);", "the text of a 'double'")]
    [InlineData("s = s + 1.5f;", "the text of a 'float'")]
    [InlineData("s += d;", "the text of a 'double'")]
    [InlineData("s = $\"{n}{d:F1}\";", "the text of a 'double'")]
    [InlineData("var t = new StringBuilder(); t.Append(d);", "the text of a 'double'")]
    [InlineData("var t = new StringBuilder(); t.Append($\"{d,5}\");", "the text of a 'double'")]
    [InlineData("s = s.ToUpper(); n = s.CompareTo(s);", "'string.ToUpper()'")]
    [InlineData("b = s.StartsWith('a') || s.EndsWith('a') || s.Contains(s) || s.StartsWith(s, StringComparison.Ordinal);", null)]
    [InlineData("n = s.IndexOf('a') + s.IndexOf(s, StringComparison.OrdinalIgnoreCase) + string.CompareOrdinal(s, s) + n.CompareTo(1) + d.CompareTo(1);", null)]
    [InlineData("s = s.ToUpperInvariant() + char.ToLowerInvariant('a') + s.Replace(s, s) + s.Trim() + s.Split(',')[0] + n + $\"{n:X4}{s,3}\";", null)]
    [InlineData("var q = new PriorityQueue<string, int>(); var m = new SortedDictionary<int, string>(); b = IsLess(n, n) && q.Count == m.Count;", null)]
    [InlineData("var m = new SortedSet<string>(StringComparer.Ordinal); var l = new List<string> { s }; l.Sort(StringComparer.Ordinal); n = m.Count;", null)]
    [InlineData("Array.Sort(new string[] { s }, StringComparer.Ordinal); n = Box<int>.Compare(1, 2) + Box<string>.Size + Plain<string>.Size();", null)]
    [InlineData("int[] a = { n }; Array.Sort(a); var l = new List<int> { n }; l.Sort(); Console.WriteLine(n); n = int.Parse(s);", null)]
    public void Finds_the_first_use_of_the_culture(string code, string? expected)
    {
        var result = Compile($"string s = \"a\"; int n = 1; double d = 1; bool b = false;\n{code}\nConsole.Write(s); Console.Write(n); Console.Write(b); if (d > 1) {{ Console.Write('d'); }}");

        Assert.NotNull(result.Program);
        Assert.Equal(expected, result.CultureUse?.What);
        Assert.Equal(expected is null ? null : 11, result.CultureUse?.Span.StartLine);
    }

    [Theory]
    [InlineData("s.Split(',', ';')", "it needs exactly one separator")]
    [InlineData("s.Split()", "it needs exactly one separator")]
    [InlineData("s.Split(new char[] { ',' })", "it needs exactly one separator")]
    [InlineData("s.Trim('a', 'b')", "it can remove white space or one 'char'")]
    [InlineData("s.TrimEnd(new char[] { 'a' })", "it can remove white space or one 'char'")]
    [InlineData("string.Join(\",\", s, s)", "pass an array or 'List' of strings")]
    [InlineData("s.ToUpper(System.Globalization.CultureInfo.InvariantCulture)", "always means the invariant culture in a native program")]
    public void Says_what_to_write_instead(string expression, string advice)
    {
        var result = Compile($"string s = \"a\";\nvar x = {expression};");

        Assert.Contains(result.Diagnostics, d => d.Code == "SS206" && d.Message.Contains(advice, StringComparison.Ordinal));
        Assert.Null(result.CultureUse);
    }

    [Theory]
    [InlineData("d.ToString((string?)null)", "the format 'null' of 'double'; use 'F0'")]
    [InlineData("d.ToString(s)", "a format of 'double' that is not a constant; use 'F0'")]
    [InlineData("d.ToString(\"E3\")", "format 'E3' of 'double'; use 'F0'")]
    public void Says_why_a_format_is_rejected(string expression, string reason)
    {
        var result = Compile($"string s = \"F2\"; double d = 1;\nvar x = {expression};");

        Assert.Contains(result.Diagnostics, d => d.Code == "SS100" && d.Message.Contains(reason, StringComparison.Ordinal));
    }

    private static FrontendResult Compile(string body) => RoslynFrontend.Compile("p.cs", $$"""
        using System;
        using System.Collections.Generic;
        using System.Text;
        static class Program
        {
            static bool IsLess<T>(T x, T y) where T : IComparable<T> => x.CompareTo(y) < 0;

            static void Main()
            {
        {{body}}
            }
        }
        static class Box<T> where T : IComparable<T>
        {
            public const int Size = 1;
            public static int Compare(T x, T y) => x.CompareTo(y);
            public static SortedSet<T> Make() => new SortedSet<T>();
        }
        static class Plain<T> { public static int Size() => 3; }
        """);
}

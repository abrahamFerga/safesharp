using SafeSharp.Frontend.Roslyn;
using SafeSharp.IR;

namespace SafeSharp.UnitTests;

/// <summary>Which strings a call counts, see ADR-0042.</summary>
public class StringLendingTests
{
    private const string Methods = """
        sealed class Person { public string Name = "n"; public void Rename(string to) { Name = to + "!"; } }
        static class Program
        {
            static int Read(string s) => s.Length;
            static int ReadNullable(string? s) => s is null ? 0 : s.Length;
            static int Change(string s) { s += "."; return s.Length; }
            static int ReadBoth(string a, string b) => a.Length + b.Length;
            static string Set(ref string s) { s = "new"; return s; }
            static int ReadAndSet(string a, ref string b) { b = "new"; return a.Length; }
        """;

    [Theory]
    [InlineData("return Read(s);", 0)]
    [InlineData("return ReadNullable(s);", 0)]
    [InlineData("return ReadBoth(s, s);", 0)]
    [InlineData("return Read(p.Name);", 0)]
    [InlineData("int n = 0; for (int i = 0; i < 9; i++) { n += Read(s); } return n;", 0)]
    [InlineData("return Change(s);", 1)] // The method changes its parameter.
    [InlineData("p.Rename(p.Name); return 0;", 1)] // The call can change the place.
    [InlineData("return ReadAndSet(s, ref s);", 1)]
    [InlineData("return ReadBoth(s, Set(ref s));", 1)] // Something before the call can change the place.
    [InlineData("ref readonly string r = ref p.Name; return Read(r);", 1)] // The place has another name.
    [InlineData("string t = s; return Read(t);", 1)] // The variable has a share of its own.
    public void A_call_counts_a_string_only_if_it_must(string body, int shares)
    {
        string method = Compile($"static int F(string s, Person p) {{ {body} }}");
        Assert.Equal(shares, method.Split(" = share ").Length - 1);
    }

    [Theory]
    [InlineData("return Read(\"text\" + s);")]
    [InlineData("return Read(\"text\");")]
    [InlineData("return ReadNullable(null);")]
    [InlineData("return Read(s == \"\" ? \"a\" + s : \"b\");")]
    public void The_caller_drops_what_only_it_has(string body)
    {
        string method = Compile($"static int F(string s, Person p) {{ {body} }}");
        Assert.Matches(@"  bb\d+:\n    drop _\d+\n    goto bb\d+", method);
    }

    [Theory]
    [InlineData("return s.Length;", true)]
    [InlineData("string t = s; return Read(s) + (s == t ? s[0] : 1);", true)]
    [InlineData("s = \"new\"; return s.Length;", false)]
    [InlineData("Set(ref s); return s.Length;", false)]
    [InlineData("int n = 0; while (n < 9) { n += s.Length; if (n == 5) { s += 1; } } return n;", false)]
    public void Only_a_parameter_that_stays_the_same_is_lent(string body, bool isLent)
    {
        string method = Compile($"static int F(string s, Person p) {{ {body} }}");
        Assert.Contains(isLent ? "_1: in str (param scoped s)" : "_1: str (param s)", method);
    }

    private static string Compile(string method)
    {
        string source = $"{Methods}\n    {method}\n    static int Main() {{ var p = new Person(); return F(\"a\" + 1, p); }}\n}}\n";
        var result = RoslynFrontend.Compile("test.cs", source);
        Assert.True(result.Program is not null, string.Join('\n', result.Diagnostics));
        return MirPrinter.Print(result.Program.Program).ReplaceLineEndings("\n").Split("fn Program.F(")[1].Split("\nfn ")[0];
    }
}

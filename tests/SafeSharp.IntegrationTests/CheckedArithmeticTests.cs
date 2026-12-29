using System.Globalization;
using System.Text;

namespace SafeSharp.IntegrationTests;

/// <summary>
/// ADR-0046: every checked operator and conversion at the limits of its types. One program has all cases, and the argument chooses the
/// one that it calculates, because a failure ends it. .NET calculates all of them in one program, which can catch the exception.
/// </summary>
public class CheckedArithmeticTests
{
    private static readonly (string Name, string[] Values)[] Integers =
    [
        ("sbyte", ["-128", "-1", "0", "1", "127"]),
        ("byte", ["0", "1", "127", "128", "255"]),
        ("short", ["-32768", "-129", "-128", "128", "32767"]),
        ("ushort", ["0", "255", "256", "32768", "65535"]),
        ("char", ["0", "127", "128", "32768", "65535"]),
        ("int", ["-2147483648", "-32769", "-32768", "-1", "0", "1", "2", "127", "255", "256", "32768", "46341", "65535", "65536", "2147483647"]),
        ("uint", ["0", "1", "2", "127", "128", "65536", "2147483647", "2147483648", "4294967295"]),
        ("long", ["-9223372036854775808", "-2147483649", "-2147483648", "-1", "0", "1", "2", "2147483648", "4294967295", "4294967296", "3037000500", "9223372036854775807"]),
        ("ulong", ["0", "1", "2", "128", "4294967295", "4294967296", "9223372036854775807", "9223372036854775808", "18446744073709551615"]),
    ];

    private static readonly string[] Doubles =
    [
        "double.NaN", "double.PositiveInfinity", "double.NegativeInfinity", "-0.0", "-0.9999999999999999", "-1.0", "-128.99", "-129.0", "127.99", "128.0", "255.99", "256.0",
        "-32768.5", "-32769.0", "32767.5", "32768.0", "65535.5", "65536.0", "-2147483648.9", "-2147483649.0", "2147483647.9", "2147483648.0", "4294967295.9", "4294967296.0",
        "-9223372036854775808.0", "-9223372036854777856.0", "9223372036854774784.0", "9223372036854775808.0", "18446744073709549568.0", "18446744073709551616.0", "1e300", "5e-324",
    ];

    /// <summary>Statements that write one number each. "z" is a zero that the compiler does not know.</summary>
    private static List<string> Cases()
    {
        var cases = new List<string>();
        foreach (var (from, values) in Integers)
        {
            foreach (string value in values)
            {
                string start = $"{from} a = {Value(from, value)};";
                cases.AddRange(Integers.Where(t => t.Name != from).Select(to => $"{start} {Write($"checked(({to.Name})a)")}"));
                cases.Add($"{start} checked {{ a++; }} {Write("a")}");
                cases.Add($"{start} checked {{ a--; }} {Write("a")}");
                cases.Add($"{start} checked {{ a *= ({from})2; }} {Write("a")}");
                if (from != "ulong")
                {
                    cases.Add($"{start} {Write("checked(-a)")}");
                }

                if (from is "int" or "uint" or "long" or "ulong")
                {
                    cases.AddRange(values.SelectMany(right => new[] { "+", "-", "*" }.Select(o => $"{start} {from} b = {Value(from, right)}; {Write($"checked(a {o} b)")}")));
                }
                else
                {
                    cases.AddRange(new[] { "+", "-", "*", "/", "<<" }.Select(o => $"{start} checked {{ a {o}= ({from})({(o == "/" && values[0][0] == '-' ? "-1" : "3")} + z); }} {Write("a")}"));
                }
            }
        }

        foreach (string value in Doubles)
        {
            cases.AddRange(Integers.Select(to => $"double a = {value} + z; {Write($"checked(({to.Name})a)")}"));
            cases.AddRange(Integers.Select(to => $"float a = (float)({value}) + z; {Write($"checked(({to.Name})a)")}"));
        }

        // One inside of the other: what is between them, such as a conversion of the inner result, belongs to the outer one.
        foreach (var (outer, inner) in new[] { ("checked", "unchecked"), ("unchecked", "checked") })
        {
            foreach (string value in Integers.Single(t => t.Name == "int").Values)
            {
                foreach (string statement in new[]
                {
                    $"long r = {inner}(a + 1);", $"long r = {inner}(a - 1);", $"var r = (ulong){inner}(a + 1);", $"long r; r = {inner}(-a);", $"long r = Wide({inner}(a * 2));",
                    $"double d = {inner}(a + 1); var r = (long)d;", $"float d = {inner}(a * 3); var r = (int)d;",
                    $"int r = {inner}((byte)(a + 300)) + 1;", $"int r = {inner}((byte)(a + 300)) + int.MaxValue;", $"int r = {inner}((short)a) * 65537;",
                    $"long r = long.MaxValue - 5; r += {inner}(a + 1);", $"long r = long.MinValue + 5; r -= {inner}(a + 1);", $"byte r = 200; r += {inner}((byte)(a + 300));",
                    $"byte r = 3; r *= {inner}((byte)a);", $"short r = 3; r <<= {inner}((byte)a);", $"byte r = 250; int d = {inner}(r += {outer}((byte)a)); r = (byte)(d + 5);",
                    $"byte r = 255; int d = {inner}(r++) + 1; r = (byte)d;", $"var r = (short){inner}((int){outer}((uint)a) + 1);", $"int r; {inner} {{ long d = {outer}(a + 1); r = (int)(d + a); }}",
                })
                {
                    cases.Add($"int a = {Value("int", value)}; {outer} {{ {statement} {Write("r")} }}");
                }
            }
        }

        return cases;

        // Not a constant, because the compiler would find an overflow itself.
        static string Value(string type, string value) => type switch
        {
            "int" => value == "-2147483648" ? "int.MinValue + z" : $"{value} + z",
            "uint" => $"{value}u + (uint)z",
            "long" => value == "-9223372036854775808" ? "long.MinValue + z" : $"{value}L + z",
            "ulong" => $"{value}UL + (ulong)z",
            _ => $"({type})({value} + z)",
        };

        // A char is written as its number.
        static string Write(string value) => $"{(value == "r" ? "" : $"var r = {value}; ")}Console.Write(Number(r));";
    }

    private const string Numbers = """
            static string Number(long value) => value.ToString();
            static string Number(ulong value) => value.ToString();
            static long Wide(long value) => value;
            static string Number(char value) => ((int)value).ToString();
        """;

    /// <summary>Methods of 40 cases, because one with all of them would take the optimizer long.</summary>
    private static string Program(List<string> cases, string main)
    {
        var source = new StringBuilder($"using System;\nstatic class Program\n{{\n{Numbers}\n");
        var groups = cases.Select((c, i) => (Case: c, Index: i)).Chunk(40).ToArray();
        for (int g = 0; g < groups.Length; g++)
        {
            source.Append(CultureInfo.InvariantCulture, $"    static void Group{g}(int number, int z)\n    {{\n        switch (number)\n        {{\n");
            foreach (var (text, index) in groups[g])
            {
                source.Append(CultureInfo.InvariantCulture, $"            case {index}: {{ {text} break; }}\n");
            }

            source.Append("        }\n    }\n");
        }

        source.Append("    static void Run(int number, int z)\n    {\n        switch (number / 40)\n        {\n");
        for (int g = 0; g < groups.Length; g++)
        {
            source.Append(CultureInfo.InvariantCulture, $"            case {g}: Group{g}(number, z); break;\n");
        }

        return source.Append(CultureInfo.InvariantCulture, $"        }}\n    }}\n{main}\n}}\n").ToString();
    }

    [Fact]
    public void Every_operation_fails_exactly_where_dotnet_throws()
    {
        var cases = Cases();
        using var directory = new TempDirectory();
        string managed = directory.Write("managed.cs", Program(cases, $$"""
                static void Main()
                {
                    for (int i = 0; i < {{cases.Count}}; i++)
                    {
                        try { Run(i, 0); } catch (OverflowException) { Console.Write("overflow"); }
                        Console.WriteLine();
                    }
                }
            """));
        var compilation = ManagedOracle.Compile(managed, directory.PathOf("managed.dll"));
        Assert.True(compilation.Succeeded, compilation.AllOutput);
        string[] expected = ManagedOracle.Execute(directory.PathOf("managed.dll")).StandardOutput.ReplaceLineEndings("\n").Split('\n')[..^1];
        Assert.Equal(cases.Count, expected.Length);
        Assert.InRange(expected.Count(e => e == "overflow"), 500, cases.Count - 500);

        string native = directory.Write("native.cs", Program(cases, """
                static void Main(string[] args)
                {
                    int number = 0;
                    foreach (char c in args[0]) { number = number * 10 + (c - '0'); }
                    Run(number, args.Length - 1);
                }
            """));
        foreach (int level in new[] { 0, 3 })
        {
            string program = SafeSharpCli.Build(native, directory.PathOf($"native{level}.exe"), level);
            Load.ForEach(Enumerable.Range(0, cases.Count), i =>
            {
                var run = SafeSharp.Backend.LLVM.ProcessRunner.Run(program, [i.ToString(CultureInfo.InvariantCulture)], NativeProgram.TimeLimit);
                string actual = run.ExitCode == 134 && FailurePlace.Remove(run.StandardError) == $"safesharp: arithmetic overflow{HostTarget.LineEnd}" ? "overflow" : $"{run.StandardOutput}{run.StandardError}";
                Assert.True(expected[i] == actual, $"O{level}, {cases[i]}: expected {expected[i]}, but was {actual} ({run.ExitCode})");
            });
        }
    }
}

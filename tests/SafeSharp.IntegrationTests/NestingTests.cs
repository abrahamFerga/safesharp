using SafeSharp.Frontend.Roslyn;
using SafeSharp.IR;

namespace SafeSharp.IntegrationTests;

/// <summary>
/// The official compiler gives up on deep nesting, because its stack is limited. Everything that SafeSharp accepts must be
/// well within its reach, and deeper programs must be diagnosed, never crash the compiler process.
/// </summary>
public class NestingTests
{
    private const int DeeperThanAnyLimit = 12_000;

    /// <summary>The start of the statement, a part to repeat, the middle, another part to repeat, and the end.</summary>
    public static TheoryData<string, string, string, string, string> Constructs => new()
    {
        { "", "{ ", "x = 2;", " }", "" },
        { "", "{ ref readonly int r# = ref x; ", "", " }", "" },
        { "", "if (x == 1) { ", "x = 2;", " }", "" },
        { "", "while (x == 1) { ", "x = 2;", " }", "" },
        { "", "if (x == 5) { x = 2; } else ", "x = 3;", "", "" },
        { "", "x = ", "2;", "", "" },
        { "x = ", "x + (", "2", ")", ";" },
        { "x = ", "- ", "x", "", ";" },
        { "c = ", "!", "c", "", ";" },
        { "x = ", "a[", "0", "]", ";" },
        { "", "a[", "0", "]", " = 1;" },
        { "c = ", "c && (", "c", ")", ";" },
        { "c = ", "(", "c", " == true)", ";" },
        { "x = ", "F(", "x", ")", ";" },
        { "x = ", "In(in y, ", "x", ")", ";" },
        { "c = ", "Not(c && ", "c", ")", ";" },
        { "", "for (int i# = 0; i# < 1; i#++) { ", "x = 2;", " }", "" },
        { "", "do { ", "x = 2;", " } while (x == 5);", "" },
        { "", "foreach (int e# in a) { ", "x = 2;", " }", "" },
        { "", "switch (x) { case 1: ", "x = 2;", " break; }", "" },
        { "x = ", "(int)(long)(", "y", ")", ";" },
        { "x = ", "c ? y : (", "2", ")", ";" },
        { "x = ", "n.Add(", "x", ")", ";" },
        { "x = ", "new N { X = ", "x", " }.X", ";" },
        { "n = ", "n + (", "n", ")", ";" },
        { "x += ", "y -= ", "2", "", ";" },
        { "x = ", "n[", "1", "]", ";" },
    };

    [Theory]
    [MemberData(nameof(Constructs))]
    public void The_deepest_accepted_program_behaves_like_dotnet(string start, string open, string middle, string close, string end)
    {
        int accepted = 1;
        for (int rejected = DeeperThanAnyLimit; rejected - accepted > 1;)
        {
            int depth = (accepted + rejected) / 2;
            bool isTooDeep = RoslynFrontend.Compile("p.cs", Nest(depth)).Diagnostics.Any(d => d.Code == DiagnosticCodes.ProgramTooComplex);
            (accepted, rejected) = isTooDeep ? (accepted, depth) : (depth, rejected);
        }

        // Every construct has one to four syntax levels.
        Assert.InRange(accepted, RoslynFrontend.MaxSyntaxDepth / 5, RoslynFrontend.MaxSyntaxDepth);
        using var directory = new TempDirectory();
        var result = DifferentialResult.Run(directory.Write("p.cs", Nest(accepted)));

        Assert.StartsWith("exit ", result.Managed);
        Assert.Equal(new DifferentialResult(result.Managed, result.Managed, result.Managed), result);

        string Nest(int depth) => Program(start + Repeat(open, depth) + middle + Repeat(close, depth) + end);
    }

    [Theory]
    [MemberData(nameof(Constructs))]
    public void Excessive_nesting_is_a_diagnostic_not_a_crash(string start, string open, string middle, string close, string end)
    {
        using var directory = new TempDirectory();
        string source = directory.Write("p.cs", Program(start + Repeat(open, DeeperThanAnyLimit) + middle + Repeat(close, DeeperThanAnyLimit) + end));

        var result = SafeSharpCli.Run("check", source, "--diagnostics-format", "json");

        Assert.Equal(1, result.ExitCode);

        // Some constructs are too deep even for the parser of the official compiler, which then reports its own error.
        Assert.Contains(JsonReport.Parse(result.StandardOutput).Diagnostics, d => d.Code is "SS103" or "CS8078");
    }

    /// <summary>Replaces # by a number, because C# does not allow two nested variables with the same name.</summary>
    private static string Repeat(string text, int count) =>
        string.Concat(Enumerable.Range(0, count).Select(i => text.Replace("#", $"{i}", StringComparison.Ordinal)));

    private static string Program(string statement) => $$"""
        struct N
        {
            public int X;
            public int this[int i] => X + i;
            public int Add(int i) { X += i; return X; }
            public static N operator +(N a, N b) => new N { X = a.X * 3 + b.X };
        }
        static class Program
        {
            static int F(int a) { return a; }
            static int In(in int a, int b) { return a + b * 3; }
            static bool Not(bool a) { return !a; }
            static int Main()
            {
                int x = 1;
                int y = 2;
                bool c = x == 1;
                var a = new int[1];
                var n = new N { X = 3 };
                {{statement}}
                if (c) { return x + n.X * 7; }
                return x + y * 11 + 100;
            }
        }
        """;
}

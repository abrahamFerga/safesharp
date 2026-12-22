using SafeSharp.Frontend.Roslyn;
using SafeSharp.IR;

namespace SafeSharp.UnitTests;

public class FrontendTests
{
    [Fact]
    public void Lowers_operands_in_evaluation_order_with_snapshots()
    {
        string mir = Lower("static class Program { static int Main() { int x = 1; return x + (x = 5); } }");

        // The first read of x is copied to _2 before the nested assignment overwrites _1.
        Assert.Equal(
            """
            fn Program.Main() -> i32 entry
              locals:
                _0: i32 (return)
                _1: i32 (local x)
                _2: i32 (temp)
                _3: i32 (temp)
              bb0:
                _1 = const 1
                _2 = copy _1
                _1 = const 5
                _3 = Add(copy _2, const 5)
                _0 = copy _3
                return

            """,
            mir,
            ignoreLineEndingDifferences: true);
    }

    [Fact]
    public void Lowers_short_circuit_to_control_flow()
    {
        string mir = Lower("static class Program { static int F(bool a, bool b) { if (a && b) return 1; return 0; } static int Main() { return F(true, false); } }");

        Assert.Equal(
            """
            fn Program.F(bool,bool) -> i32
              locals:
                _0: i32 (return)
                _1: bool (param a)
                _2: bool (param b)
                _3: bool (temp)
                _4: bool (temp)
              bb0:
                _3 = copy _1
                branch copy _3 ? bb3 : bb2
              bb1:
                _0 = const 1
                return
              bb2:
                _0 = const 0
                return
              bb3:
                _4 = copy _2
                branch copy _4 ? bb1 : bb2

            fn Program.Main() -> i32 entry
              locals:
                _0: i32 (return)
                _1: i32 (temp)
              bb0:
                _1 = call Program.F(bool,bool) [const true, const false] then bb1
              bb1:
                _0 = copy _1
                return

            """,
            mir,
            ignoreLineEndingDifferences: true);
    }

    /// <summary>MIR is the same for every target; the backend writes the line end of its target (ADR-0015).</summary>
    [Fact]
    public void Lowers_the_end_of_a_line_to_a_statement_of_its_own()
    {
        string mir = Lower("static class Program { static int Main() { System.Console.WriteLine(\"a\"); System.Console.WriteLine(); return 0; } }");

        Assert.Equal(
            """
            fn Program.Main() -> i32 entry
              locals:
                _0: i32 (return)
              bb0:
                write const "a"
                write_line_end
                write_line_end
                _0 = const 0
                return

            """,
            mir,
            ignoreLineEndingDifferences: true);
    }

    [Fact]
    public void Reports_csharp_warnings_without_rejecting()
    {
        var result = RoslynFrontend.Compile("p.cs", "static class Program { static int Main() { return 0; return 1; } }");

        Assert.NotNull(result.Program);
        var warning = Assert.Single(result.Diagnostics);
        Assert.Equal(("CS0162", DiagnosticSeverity.Warning), (warning.Code, warning.Severity));
    }

    [Fact]
    public void Reports_all_unsupported_constructs_in_source_order()
    {
        const string source = """
            static class Program
            {
                static int B() { return checked(One() + 2); }
                static int A() { return One() is > 1 ? 1 : 2; }
                static int One() { return 1; }
                static int Main() { return System.Math.ILogB(One()); }
            }
            """;

        var first = RoslynFrontend.Compile("p.cs", source);
        var second = RoslynFrontend.Compile("p.cs", source);

        Assert.Null(first.Program);
        Assert.Equal(first.Diagnostics, second.Diagnostics);
        Assert.Equal(
            [("SS100", 3, 29), ("SS100", 4, 38), ("SS206", 6, 32)],
            first.Diagnostics.Select(d => (d.Code, d.Span!.StartLine, d.Span.StartColumn)));
    }

    [Fact]
    public void Uses_the_pinned_language_version()
    {
        // C# 13 and later features must not become available by upgrading Roslyn.
        var result = RoslynFrontend.Compile("p.cs", "static class Program { static void F(params System.ReadOnlySpan<int> x) { } static int Main() { return 0; } }");

        Assert.Null(result.Program);
        Assert.Equal("CS9202", Assert.Single(result.Diagnostics).Code);
    }

    [Fact]
    public void Rejects_excessive_nesting_instead_of_crashing()
    {
        string sum = string.Join(" + ", Enumerable.Repeat("x", 20_000));

        var result = RoslynFrontend.Compile("p.cs", $"static class Program {{ static int Main() {{ int x = 1; return {sum}; }} }}");

        Assert.Null(result.Program);
        Assert.Equal(DiagnosticCodes.ProgramTooComplex, Assert.Single(result.Diagnostics).Code);
    }

    [Fact]
    public void Verification_memory_does_not_grow_with_blocks_times_locals()
    {
        // 20,000 branches need about 3 GB if every temporary is tracked in every block.
        string body = string.Concat(Enumerable.Repeat("if (x < 100) x = x + 1; ", 20_000));
        var result = RoslynFrontend.Compile("p.cs", $"static class Program {{ static int Main() {{ int x = 1; {body} return x; }} }}");

        var program = result.Program!.Program;
        long before = GC.GetAllocatedBytesForCurrentThread();
        Assert.True(MirVerifier.TryVerify(program, out _, out _));
        Assert.InRange(GC.GetAllocatedBytesForCurrentThread() - before, 0, 400_000_000);
    }

    private static string Lower(string source)
    {
        var result = RoslynFrontend.Compile("p.cs", source);
        Assert.Empty(result.Diagnostics);
        return MirPrinter.Print(result.Program!.Program);
    }
}

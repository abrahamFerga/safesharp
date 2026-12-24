using Microsoft.CodeAnalysis.CSharp;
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
                static int A() { return One() is var x ? 1 : 2; }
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
        // Exactly C# 15 (ADR-0020), never Latest, LatestMajor, Preview or Default, so that a newer Roslyn package
        // cannot widen the language by itself.
        Assert.Equal(LanguageVersion.CSharp15, RoslynFrontend.SourceLanguageVersion);
    }

    [Fact]
    public void Binds_against_the_reference_pack_of_the_pinned_runtime()
    {
        // The runtime version that the SDK of global.json bundles (ADR-0020), whatever patch runtime the tests run on.
        Assert.Equal(11, Version.Parse(ReferenceAssemblies.PackVersion).Major);
        string runtime = Path.GetDirectoryName(typeof(object).Assembly.Location)!;
        string expected = ReferenceAssemblies.PackDirectory(runtime, ReferenceAssemblies.PackVersion) + Path.DirectorySeparatorChar;
        Assert.NotEmpty(ReferenceAssemblies.Net110);
        Assert.All(ReferenceAssemblies.Net110, reference =>
            Assert.StartsWith(expected, ((Microsoft.CodeAnalysis.PortableExecutableReference)reference).FilePath, StringComparison.Ordinal));
    }

    [Fact]
    public void Takes_the_reference_pack_by_the_version_of_the_sdk_not_of_the_runtime()
    {
        // A runtime 11.0.99 installed without its SDK, beside the pack 11.0.1 of the SDK that built the compiler.
        string root = Path.GetFullPath(Path.Combine(Path.GetTempPath(), "dotnet"));
        string runtime = Path.Combine(root, "shared", "Microsoft.NETCore.App", "11.0.99");

        Assert.Equal(
            Path.Combine(root, "packs", "Microsoft.NETCore.App.Ref", "11.0.1", "ref", "net11.0"),
            ReferenceAssemblies.PackDirectory(runtime, "11.0.1"));
    }

    [Fact]
    public void Loads_only_the_reference_pack_of_the_sdk_beside_a_newer_runtime_and_pack()
    {
        // A .NET root with the runtime 11.0.99 and the packs 11.0.1 and 11.0.99: the compiler built by the SDK that
        // bundles 11.0.1 loads the pack 11.0.1, whatever runtime it runs on.
        // Normalized like the paths that Load returns, also when the temporary path is not.
        string root = Path.GetFullPath(Directory.CreateTempSubdirectory("safesharp-dotnet-").FullName);
        try
        {
            string runtime = Directory.CreateDirectory(Path.Combine(root, "shared", "Microsoft.NETCore.App", "11.0.99")).FullName;
            string realPack = ReferenceAssemblies.PackDirectory(
                Path.GetDirectoryName(typeof(object).Assembly.Location)!, ReferenceAssemblies.PackVersion);
            foreach (var (version, name) in new[] { ("11.0.1", "Pinned.dll"), ("11.0.99", "Newer.dll") })
            {
                string folder = Directory.CreateDirectory(Path.Combine(root, "packs", "Microsoft.NETCore.App.Ref", version, "ref", "net11.0")).FullName;
                File.Copy(Path.Combine(realPack, "System.Runtime.dll"), Path.Combine(folder, name));
            }

            var loaded = ReferenceAssemblies.Load(runtime, "11.0.1");

            var reference = (Microsoft.CodeAnalysis.PortableExecutableReference)Assert.Single(loaded);
            Assert.Equal(
                Path.Combine(root, "packs", "Microsoft.NETCore.App.Ref", "11.0.1", "ref", "net11.0", "Pinned.dll"),
                reference.FilePath);
            var missing = Assert.Throws<DirectoryNotFoundException>(() => ReferenceAssemblies.Load(runtime, "11.0.2"));
            Assert.Contains(Path.Combine(root, "packs", "Microsoft.NETCore.App.Ref", "11.0.2", "ref", "net11.0"), missing.Message);
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public void Rejects_csharp_13_syntax_that_is_valid_csharp_15()
    {
        // params collections are valid C# since 13, but outside the subset (ADR-0020): the official compiler accepts
        // them, the syntax allowlist rejects them.
        var result = RoslynFrontend.Compile("p.cs", "static class Program { static void F(params System.ReadOnlySpan<int> x) { } static int Main() { return 0; } }");

        Assert.Null(result.Program);
        Assert.Equal(DiagnosticCodes.UnsupportedFeature, Assert.Single(result.Diagnostics).Code);
    }

    /// <summary>The escape sequence \e of C# 13 (ADR-0020), wherever a backslash starts an escape.</summary>
    [Theory]
    [InlineData("""char c = '\e'; return c;""")]
    [InlineData("""string s = "a\e"; return s.Length;""")]
    [InlineData("""string s = "\\\e"; return s.Length;""")]
    [InlineData("""int n = 1; string s = $"{n}\e"; return s.Length;""")]
    public void Rejects_the_escape_sequence_e(string body)
    {
        var result = RoslynFrontend.Compile("p.cs", $$"""static class Program { static int Main() { {{body}} } }""");

        Assert.Null(result.Program);
        var error = Assert.Single(result.Diagnostics);
        Assert.Equal((DiagnosticCodes.UnsupportedFeature, @"not supported: escape sequence '\e'"), (error.Code, error.Message));
    }

    /// <summary>An escaped backslash before an e, and a backslash in a verbatim string, are no \e.</summary>
    [Theory]
    [InlineData("""string s = "\\e"; return s.Length;""")]
    [InlineData("""string s = @"\e"; return s.Length;""")]
    [InlineData("""char c = '\x1b'; return c;""")]
    public void Accepts_text_that_only_looks_like_the_escape_sequence_e(string body)
    {
        var result = RoslynFrontend.Compile("p.cs", $$"""static class Program { static int Main() { {{body}} } }""");

        Assert.NotNull(result.Program);
        Assert.Empty(result.Diagnostics);
    }

    /// <summary>
    /// Verbatim and raw interpolated strings are rejected for their own tokens, but a backslash in them is no escape,
    /// so they get no error about \e.
    /// </summary>
    [Theory]
    [InlineData("""int n = 1; string s = $@"{n}\e"; return s.Length;""")]
    [InlineData("""int n = 1; string s = @$"{n}\e"; return s.Length;""")]
    [InlineData(""""int n = 1; string s = $"""{n}\e"""; return s.Length;"""")]
    [InlineData(""""int n = 1; string s = $$"""{{n}}\e"""; return s.Length;"""")]
    public void Reports_no_escape_sequence_e_in_verbatim_or_raw_interpolated_strings(string body)
    {
        var result = RoslynFrontend.Compile("p.cs", $$"""static class Program { static int Main() { {{body}} } }""");

        Assert.Null(result.Program);
        Assert.NotEmpty(result.Diagnostics);
        Assert.DoesNotContain(result.Diagnostics, d => d.Message.Contains("escape sequence", StringComparison.Ordinal));
    }

    [Fact]
    public void Rejects_excessive_nesting_instead_of_crashing()
    {
        string sum = string.Join(" + ", Enumerable.Repeat("x", 20_000));

        var result = RoslynFrontend.Compile("p.cs", $"static class Program {{ static int Main() {{ int x = 1; return {sum}; }} }}");

        Assert.Null(result.Program);
        Assert.Equal(DiagnosticCodes.ProgramTooComplex, Assert.Single(result.Diagnostics).Code);
    }

    /// <summary>
    /// Counts the arrays inside each other in one type, also through type arguments, but not those next to each other or in the
    /// length of an array.
    /// </summary>
    [Theory]
    [InlineData("static void F<T>(T?[]?[]?[]?[]?[]? x) { }", true)]
    [InlineData("static void F<T>(T?[]?[]?[]?[]?[]?[]? x) { }", false)]
    [InlineData("static void F() { int[][][][][][]? x = null; }", false)]
    [InlineData("static int[]?[]?[]?[]?[]?[]? F() => null;", false)]
    [InlineData("static void F<T>(System.Collections.Generic.List<T?[]?[]?>?[]?[]?[]? x) { }", true)]
    [InlineData("static void F<T>(System.Collections.Generic.List<T?[]?[]?[]?>?[]?[]?[]? x) { }", false)]
    [InlineData("static void F<T>() { F<T?[]?[]?[]?[]?[]?[]?>(); }", false)]
    [InlineData("static void F<T>(System.Collections.Generic.Dictionary<int, int[]?[]?[]?> x, int[]?[]?[]?[]? y) { }", true)]
    [InlineData("static int F() => new int[new int[new int[new int[new int[new int[1].Length].Length].Length].Length].Length].Length;", true)]
    public void Rejects_arrays_nested_too_deep(string member, bool isValid)
    {
        var errors = RoslynFrontend.Compile("p.cs", $"static class Program {{ static int Main() => 0;\n{member} }}").Diagnostics
            .Where(d => d.Severity == IR.DiagnosticSeverity.Error);

        Assert.Equal(
            isValid ? [] : [(DiagnosticCodes.ProgramTooComplex, "a type has more than 5 levels of arrays; put the inner ones into a class", 2)],
            errors.Select(e => (e.Code, e.Message, e.Span!.StartLine)));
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

    /// <summary>
    /// The object that a method is called on is lent to it, so the MIR verifier rejects a method that replaces it or gives it
    /// away, see ADR-0025. A struct is a value, and C# can assign it as a whole.
    /// </summary>
    [Fact]
    public void Lends_its_object_to_a_method_of_a_class()
    {
        string mir = Lower("""
            sealed class Box { int _value; public void Set(int value) { _value = value; } public int Get() => _value; }
            struct Point { int _x; public Point(int x) { _x = x; } public void Move() { this = new Point(_x + 1); } public readonly int X() => _x; }
            static class Program
            {
                static int Main() { var b = new Box(); b.Set(1); var p = new Point(2); p.Move(); return b.Get() + p.X(); }
            }
            """);

        Assert.Contains("_1: lent ref Own<Box> (param this)", mir);
        Assert.Contains("_1: lent in Own<Box> (param this)", mir);
        Assert.Contains("_1: ref Val<Point> (param scoped this)", mir);
        Assert.Contains("_1: in Val<Point> (param scoped this)", mir);
    }

    private static string Lower(string source)
    {
        var result = RoslynFrontend.Compile("p.cs", source);
        Assert.Empty(result.Diagnostics);
        return MirPrinter.Print(result.Program!.Program);
    }
}

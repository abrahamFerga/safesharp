using System.Text.Json;
using SafeSharp.Backend.LLVM;
using SafeSharp.Cli;
using SafeSharp.Frontend.Roslyn;
using SafeSharp.IR;

namespace SafeSharp.IntegrationTests;

/// <summary>Programs of more than one file on the command line, see ADR-0032. The fixtures cover the language.</summary>
public class SeveralFilesTests
{
    private const string Main = "static class Program { static int Main() => Other.Value; }";
    private const string Other = "static class Other { public const int Value = 42; }";

    [Theory]
    [InlineData("p.cs", "q.cs")]
    [InlineData("q.cs", "p.cs")]
    [InlineData(".")]
    [InlineData("p.cs", "sub")]
    [InlineData("sub", "p.cs")]
    [InlineData("sub/../sub/", "p.cs")]
    public void Files_and_folders_are_one_program(params string[] sources)
    {
        using var directory = new TempDirectory();
        directory.Write("p.cs", Main);
        bool hasFolder = sources is not ["p.cs", "q.cs"] and not ["q.cs", "p.cs"];
        Directory.CreateDirectory(directory.PathOf("sub"));
        directory.Write(hasFolder ? "sub/q.cs" : "q.cs", Other);

        var result = SafeSharpCli.RunIn(directory.Root, ["build", .. sources, "-o", "p.exe"]);

        Assert.True(result.Succeeded, result.AllOutput);
        Assert.Equal(42, NativeProgram.Execute(directory.PathOf("p.exe")).ExitCode);
    }

    /// <summary>MSBuild itself lists the files of the same folder.</summary>
    [Fact]
    public void A_folder_has_the_files_that_dotnet_build_compiles()
    {
        using var directory = new TempDirectory();
        string[] files =
        [
            "p.cs", "UPPER.CS", ".hidden.cs", "a b.cs", "none.txt", "none.csx", "none.cs.bak", "bin/b.cs", "bin/x/b.cs", "obj/o.cs", "binary/y.cs",
            "sub/s.cs", "sub/bin/b.cs", "sub/obj/o.cs", "sub/.dot/d.cs", ".dot/d.cs", "sub/deeper/still/z.cs", "Sub2/.g.cs",
        ];
        foreach (string file in files)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(directory.PathOf(file))!);
            directory.Write(file, "");
        }

        directory.Write("global.json", $$"""{ "sdk": { "version": "{{ManagedOracle.SdkVersion}}" } }""");
        directory.Write("app.csproj", """<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><TargetFramework>net11.0</TargetFramework></PropertyGroup></Project>""");
        var listed = ProcessRunner.Run(ManagedOracle.DotNet, ["msbuild", "-getItem:Compile"], TimeSpan.FromMinutes(2), directory.Root);
        Assert.True(listed.Succeeded, listed.AllOutput);
        using var items = JsonDocument.Parse(listed.StandardOutput);
        var expected = items.RootElement.GetProperty("Items").GetProperty("Compile").EnumerateArray()
            .Select(i => i.GetProperty("Identity").GetString()!.Replace('\\', '/')).Order(StringComparer.Ordinal).ToArray();

        var found = SourcePaths.Expand([directory.Root]).Select(f => Path.GetRelativePath(directory.Root, f).Replace('\\', '/')).Order(StringComparer.Ordinal).ToArray();

        Assert.Equal(expected, found);
        Assert.Equal(10, found.Length);
    }

    [Theory]
    [InlineData("p.cs", "./p.cs")]
    [InlineData("p.cs", ".")]
    [InlineData(".", "sub")]
    public void The_same_file_twice_is_invalid_usage(params string[] sources)
    {
        using var directory = new TempDirectory();
        directory.Write("p.cs", Main);
        Directory.CreateDirectory(directory.PathOf("sub"));
        directory.Write("sub/q.cs", Other);

        var result = SafeSharpCli.RunIn(directory.Root, ["check", .. sources]);

        Assert.Equal(2, result.ExitCode);
        Assert.Contains("was specified more than once", result.StandardError);
    }

    [Theory]
    [InlineData("missing.cs")]
    [InlineData("empty")]
    public void A_source_that_cannot_be_read_is_SS001(string source)
    {
        using var directory = new TempDirectory();
        directory.Write("p.cs", Main);
        Directory.CreateDirectory(directory.PathOf("empty/bin"));
        directory.Write("empty/bin/b.cs", Other);

        var result = SafeSharpCli.RunIn(directory.Root, "check", "p.cs", source, "--diagnostics-format", "json");

        Assert.Equal(3, result.ExitCode);
        var diagnostic = Assert.Single(JsonReport.Parse(result.StandardOutput).Diagnostics);
        Assert.Equal("SS001", diagnostic.Code);
        Assert.Contains(source, diagnostic.Message);
    }

    /// <summary>It could form a cycle, as here. The folder that the command line names can be a link.</summary>
    [Fact]
    public void A_link_to_a_folder_is_refused_inside_a_folder()
    {
        Assert.SkipWhen(HostTarget.IsWindows, "Creating a symbolic link needs a privilege on Windows.");
        using var directory = new TempDirectory();
        Directory.CreateDirectory(directory.PathOf("app"));
        directory.Write("app/p.cs", "static class Program { static int Main() => 42; }");
        Directory.CreateSymbolicLink(directory.PathOf("link"), directory.PathOf("app"));
        Assert.Equal(0, SafeSharpCli.Run("check", directory.PathOf("link")).ExitCode);

        Directory.CreateSymbolicLink(directory.PathOf("app/again"), directory.PathOf("app"));
        var result = SafeSharpCli.Run("check", directory.PathOf("app"));

        Assert.Equal(3, result.ExitCode);
        Assert.Matches("^error SS001: the folder '.*again' is a link", result.StandardError);
    }

    [Theory]
    [InlineData("sub/q.cs", 2)]
    [InlineData("./sub/../sub/q.cs", 2)]
    [InlineData("link.cs", 3)]
    public void No_source_is_replaced_by_the_output(string output, int status)
    {
        Assert.SkipWhen(HostTarget.IsWindows && status == 3, "Creating a symbolic link needs a privilege on Windows.");
        using var directory = new TempDirectory();
        directory.Write("p.cs", Main);
        Directory.CreateDirectory(directory.PathOf("sub"));
        string second = directory.Write("sub/q.cs", Other);
        if (status == 3)
        {
            File.CreateSymbolicLink(directory.PathOf("link.cs"), second);
        }

        var result = SafeSharpCli.RunIn(directory.Root, "emit-mir", "p.cs", "sub", "-o", output);

        Assert.Equal(status, result.ExitCode);
        Assert.Contains(status == 2 ? "would overwrite the source file" : "is one of the source files", result.StandardError);
        Assert.Equal(Other, File.ReadAllText(second));
    }

    [Fact]
    public void The_output_can_differ_from_the_folder_by_case_where_files_can()
    {
        using var directory = new TempDirectory();
        Directory.CreateDirectory(directory.PathOf("App"));
        directory.Write("App/p.cs", "static class Program { static int Main() => 42; }");

        var same = SafeSharpCli.RunIn(directory.Root, "build", "App", "-o", "App");
        Assert.Equal(2, same.ExitCode);
        Assert.Contains("has the name of the source folder 'App'", same.StandardError);

        var other = SafeSharpCli.RunIn(directory.Root, "build", "App", "-o", "app");
        Assert.Equal(HostTarget.IsWindows ? 2 : 0, other.ExitCode);
    }

    /// <summary>The official compiler does not track null in such a file, which changes its warnings only.</summary>
    [Theory]
    [InlineData("q.g.cs", "")]
    [InlineData("q.designer.cs", "")]
    [InlineData("q.cs", "// <auto-generated/>\n")]
    public void A_file_that_looks_generated_is_like_any_other(string name, string start)
    {
        const string Text = "using System.Collections.Generic;\nsealed class Item { public string? Text; }\n"
            + "static class Other { public static int Value() => Count(new List<Item>()); static int Count(List<Item> l) { l.Add(new Item()); return l.Count; } }";
        using var directory = new TempDirectory();
        directory.Write("p.cs", Main.Replace("Value", "Value()", StringComparison.Ordinal));
        directory.Write(name, start + Text);

        var result = SafeSharpCli.RunIn(directory.Root, "check", ".");

        Assert.True(result.Succeeded, result.AllOutput);
    }

    [Fact]
    public void Every_file_shows_its_errors()
    {
        var result = RoslynFrontend.Compile([
            new SourceFile("a.cs", "class A { }"u8.ToArray()),
            new SourceFile("b.cs", "static class Program { static int Main() { string s = \"\\e\"; return s.Length; } }"u8.ToArray())]);

        Assert.Equal(["a.cs", "b.cs"], result.Diagnostics.Select(d => d.Span!.File));
    }

    [Fact]
    public void Diagnostics_are_in_the_order_of_the_paths()
    {
        using var directory = new TempDirectory();
        directory.Write("b.cs", "static class Program\n{\n    static int Main() { try { return 0; } catch { return 1; } }\n}");
        directory.Write("a.cs", "class A { }");

        var result = SafeSharpCli.RunIn(directory.Root, "check", "b.cs", "a.cs");

        Assert.Matches(@"^a\.cs\(1,7\): error SS100.*\r?\nb\.cs\(3,25\): error SS100.*\r?\n$", result.StandardError);
        Assert.Equal(result.StandardError, SafeSharpCli.RunIn(directory.Root, "check", "a.cs", "b.cs").StandardError);
    }

    [Fact]
    public void An_encoding_error_names_its_file()
    {
        var result = RoslynFrontend.Compile([new SourceFile("p.cs", "static class Program { }"u8.ToArray()), new SourceFile("q.cs", [(byte)'/', (byte)'/', 0xFF])]);

        var diagnostic = Assert.Single(result.Diagnostics);
        Assert.Equal(DiagnosticCodes.InvalidSourceEncoding, diagnostic.Code);
        Assert.Contains("'q.cs'", diagnostic.Message);
    }

    [Fact]
    public void The_order_of_the_files_does_not_change_the_module()
    {
        string[] programs = [.. Fixture.Load("differential").Values.Select(f => f.SourcePath).Where(Directory.Exists)];
        Assert.NotEmpty(programs);
        Assert.All(programs, program =>
        {
            SourceFile[] files = [.. ManagedOracle.Sources(program).Select(f => new SourceFile(f, File.ReadAllBytes(f)))];
            Assert.InRange(files.Length, 2, int.MaxValue);
            string expected = ModuleOf(files);
            for (int start = 1; start < files.Length; start++)
            {
                Assert.Equal(expected, ModuleOf([.. files[start..], .. files[..start]]));
            }

            Assert.Equal(expected, ModuleOf([.. files.Reverse()]));
        });

        static string ModuleOf(SourceFile[] files)
        {
            var result = RoslynFrontend.Compile(files);
            return LlvmEmitter.Emit(result.Program!, Path.GetFileName(result.MainFile!), NativeTargets.Host);
        }
    }
}

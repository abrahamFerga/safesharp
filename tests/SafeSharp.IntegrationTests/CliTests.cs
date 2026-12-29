using System.Diagnostics;
using System.Runtime.Versioning;
using System.Text;
using SafeSharp.Backend.LLVM;
using SafeSharp.Cli;

namespace SafeSharp.IntegrationTests;

public class CliTests
{
    private const string Valid = "static class Program { static int Main() { return 42; } }";
    private const string Rejected = "static class Program { static int Main() { try { return 1; } finally { } } }";

    [Fact]
    public void Prints_version_and_help()
    {
        Assert.Equal((0, "0.1.0"), (SafeSharpCli.Run("--version").ExitCode, SafeSharpCli.Run("--version").AllOutput));
        Assert.Equal(0, SafeSharpCli.Run("--help").ExitCode);
        Assert.Equal(2, SafeSharpCli.Run().ExitCode);
    }

    [Theory]
    [InlineData("compile", "p.cs")]
    [InlineData("check")]
    [InlineData("check", "p.cs", "-o", "p.exe")]
    [InlineData("check", "p.cs", "--opt", "3")]
    [InlineData("check", "p.cs", "--diagnostics-format", "xml")]
    [InlineData("contracts")]
    [InlineData("contracts", "p.cs", "-o")]
    [InlineData("contracts", "p.cs", "-o", "p.cs")]
    [InlineData("contracts", "p.cs", "--opt", "0")]
    [InlineData("build", "p.cs")]
    [InlineData("build", "p.cs", "-o")]
    [InlineData("build", "p.cs", "-o", "p.cs")]
    [InlineData("build", "p.cs", "q.cs", "-o", "q.cs")]
    [InlineData("check", "p.cs", "p.cs")]
    [InlineData("check", "p.cs", "")]
    [InlineData("build", "p.cs", "-o", "p.exe", "-o", "q.exe")]
    [InlineData("build", "p.cs", "-o", "p.exe", "--opt", "2")]
    [InlineData("build", "p.cs", "-o", "p.exe", "--no-locations", "--no-locations")]
    [InlineData("check", "p.cs", "--no-locations")]
    [InlineData("build", "p.cs", "-o", "p.exe", "--unsafe")]
    public void Rejects_invalid_usage(params string[] arguments)
    {
        var result = SafeSharpCli.Run(arguments);

        Assert.Equal(2, result.ExitCode);
        Assert.StartsWith("safesharp: ", result.StandardError);
    }

    /// <summary>ADR-0029, 2.9. The source does not exist: the arguments are refused before anything is read.</summary>
    [Theory]
    [InlineData("'build' cannot write to standard output; -o must name a file", "build", "p.cs", "-o", "-")]
    [InlineData("'-o -' and '--diagnostics-format json' would both write to standard output", "emit-mir", "p.cs", "-o", "-", "--diagnostics-format", "json")]
    [InlineData("'-o -' and '--diagnostics-format json' would both write to standard output", "emit-llvm", "p.cs", "--diagnostics-format", "json", "-o", "-")]
    [InlineData("'contracts' and '--diagnostics-format json' would both write to standard output; name a file with -o", "contracts", "p.cs", "--diagnostics-format", "json")]
    [InlineData("'-o -' and '--diagnostics-format json' would both write to standard output", "contracts", "p.cs", "-o", "-", "--diagnostics-format", "json")]
    [InlineData("'check' does not write an output file", "check", "p.cs", "-o", "-")]
    public void Rejects_standard_output_where_it_has_no_use(string message, params string[] arguments)
    {
        using var directory = new TempDirectory();

        var result = SafeSharpCli.RunIn(directory.Root, arguments);

        Assert.Equal((2, ""), (result.ExitCode, result.StandardOutput));
        Assert.Equal($"safesharp: {message}", result.StandardError.Split('\n')[0].TrimEnd());
        Assert.Empty(Directory.GetFileSystemEntries(directory.Root));
    }

    /// <summary>
    /// A valid program with a warning and with identifiers outside of ASCII, whose MIR and LLVM IR are longer than a pipe
    /// holds: 64 KiB on Linux, less on Windows.
    /// </summary>
    private static readonly string Long = $$"""
        static class Program
        {
            static int Größe(int 名) { int unused = 1; {{string.Concat(Enumerable.Repeat("名 = 名 * 31 + 7; ", 2000))}} return 名; }
            static int Main() { return Größe(1) & 63; }
        }
        """;

    /// <summary>
    /// The shell writes the standard output to a file, so that the test compares bytes: a reader of text would hide a byte
    /// order mark. The warning goes to the standard error, as without '-o -'.
    /// </summary>
    [Theory]
    [InlineData("emit-mir")]
    [InlineData("emit-llvm")]
    public void Dash_writes_the_bytes_of_the_output_file_to_standard_output(string command)
    {
        using var directory = new TempDirectory();
        directory.Write("p.cs", Long);
        var file = SafeSharpCli.RunIn(directory.Root, command, "p.cs", "-o", "file");
        Assert.True(file.Succeeded, file.AllOutput);

        var redirected = SafeSharpCli.RunInShell(directory.Root, $"{command} p.cs -o - > redirected");

        Assert.Equal((0, ""), (redirected.ExitCode, redirected.StandardOutput));
        Assert.Contains("warning CS0219", redirected.StandardError);
        Assert.Equal(file.StandardError, redirected.StandardError);
        Assert.Equal(["file", "p.cs", "redirected"], Directory.GetFileSystemEntries(directory.Root).Select(Path.GetFileName).Order());
        byte[] expected = File.ReadAllBytes(directory.PathOf("file"));
        Assert.True(expected.Length > 65536, $"only {expected.Length} bytes");
        Assert.Equal(expected, File.ReadAllBytes(directory.PathOf("redirected")));
    }

    /// <summary>Only '-' itself is the standard output; './-' is a file, as the output and as the source.</summary>
    [Fact]
    public void Another_spelling_of_dash_names_a_file()
    {
        using var directory = new TempDirectory();
        directory.Write("p.cs", Valid);

        var written = SafeSharpCli.RunIn(directory.Root, "emit-mir", "p.cs", "-o", "./-");
        Assert.Equal((0, ""), (written.ExitCode, written.AllOutput));
        string mir = File.ReadAllText(directory.PathOf("-"));
        Assert.StartsWith("fn ", mir);

        directory.Write("-", Valid);
        var read = SafeSharpCli.RunIn(directory.Root, "emit-mir", "./-", "-o", "-");
        Assert.Equal((0, mir, ""), (read.ExitCode, read.StandardOutput, read.StandardError));
        Assert.Equal(Valid, File.ReadAllText(directory.PathOf("-")));
    }

    [Theory]
    [InlineData("emit-mir")]
    [InlineData("contracts")]
    [InlineData("emit-llvm")]
    public void Dash_writes_nothing_for_a_rejected_source(string command)
    {
        using var directory = new TempDirectory();
        directory.Write("p.cs", Rejected);

        var result = SafeSharpCli.RunIn(directory.Root, command, "p.cs", "-o", "-");

        Assert.Equal((1, ""), (result.ExitCode, result.StandardOutput));
        Assert.Equal("p.cs(1,44): error SS100: not supported: C# syntax 'TryStatement'", result.StandardError.Trim());
        Assert.Single(Directory.GetFileSystemEntries(directory.Root));
    }

    /// <summary>The LLVM verifier checks a module before it is written, so a toolchain that cannot run leaves nothing.</summary>
    [Fact]
    public void Dash_writes_nothing_when_the_module_cannot_be_verified()
    {
        using var directory = new TempDirectory();
        directory.Write("p.cs", Valid);

        var result = SafeSharpCli.RunIn(directory.Root, e => e[NativeToolchain.LlvmVariable] = directory.Root, "emit-llvm", "p.cs", "-o", "-");

        Assert.Equal((3, ""), (result.ExitCode, result.StandardOutput));
        Assert.Contains("error SS300: ", result.StandardError);
        Assert.Single(Directory.GetFileSystemEntries(directory.Root));
    }

    /// <summary>
    /// A reader that stops early, such as head, is no error: .NET ignores a closed pipe on both hosts (ADR-0019). The rest
    /// of the module is longer than the pipe holds, so it is written after the reader has gone.
    /// </summary>
    [Fact]
    public async Task A_reader_of_standard_output_that_goes_away_is_no_error()
    {
        using var directory = new TempDirectory();
        directory.Write("p.cs", Long);
        var start = new ProcessStartInfo(SafeSharpCli.Executable, ["emit-mir", "p.cs", "-o", "-"])
        {
            UseShellExecute = false,
            WorkingDirectory = directory.Root,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        };

        var limit = TimeSpan.FromMinutes(2);
        var token = TestContext.Current.CancellationToken;
        using var process = Process.Start(start)!;
        try
        {
            var error = process.StandardError.ReadToEndAsync(token);
            string? first = await process.StandardOutput.ReadLineAsync(token).AsTask().WaitAsync(limit, token);
            process.StandardOutput.Close();
            await process.WaitForExitAsync(token).WaitAsync(limit, token);

            Assert.StartsWith("fn ", first);
            Assert.Equal(0, process.ExitCode);
            Assert.DoesNotContain("error", await error);
        }
        finally
        {
            if (!process.HasExited)
            {
                process.Kill(entireProcessTree: true);
            }
        }
    }

    /// <summary>
    /// An error of the system while the module is written is reported as one of the output file would be. Program disposes
    /// the writer afterwards, which must not write again: the error would then end the command without a diagnostic.
    /// </summary>
    [Theory]
    [InlineData("emit-mir")]
    [InlineData("contracts")]
    [InlineData("emit-llvm")]
    public void An_error_of_standard_output_is_reported(string command)
    {
        using var directory = new TempDirectory();
        string source = directory.Write("p.cs", Valid);
        using var error = new StringWriter();

        int exitCode;
        using (var output = new StreamWriter(new FullStream()))
        {
            exitCode = CliApplication.Run([command, source, "-o", "-"], output, error);
        }

        Assert.Equal((3, "error SS300: cannot write to standard output: the disk is full"), (exitCode, error.ToString().Trim()));
    }

    private sealed class FullStream : MemoryStream
    {
        public override void Write(ReadOnlySpan<byte> buffer) => throw new IOException("the disk is full");
    }

    /// <summary>The same with real descriptors: a full device (ENOSPC), and one that is open only for reading (EBADF).</summary>
    [Theory]
    [InlineData("--output", "/dev/full", "No space left on device")]
    [InlineData("--read-only-output", "/dev/null", "Access to the path is denied.")]
    public void Linux_reports_a_standard_output_that_cannot_be_written(string option, string device, string reason)
    {
        HostTarget.RequireLinux("devices of Linux; An_error_of_standard_output_is_reported runs on both hosts");
        using var directory = new TempDirectory();
        string source = directory.Write("p.cs", Valid);

        var result = ProcessRunner.Run(
            ProgramLauncher.Executable, [option, device, SafeSharpCli.Executable, "emit-mir", source, "-o", "-"], TimeSpan.FromMinutes(2));

        Assert.Equal(3, result.ExitCode);
        Assert.StartsWith($"error SS300: cannot write to standard output: {reason}", result.StandardError);
    }

    /// <summary>A warning and the path of the source do not get into the contracts, and the lines end in the same way on both hosts.</summary>
    [Fact]
    public void Contracts_go_to_standard_output_or_to_a_file()
    {
        using var directory = new TempDirectory();
        directory.Write("p.cs", """
            sealed class Box { public int Value; public void Größer(int n) { int unused = 1; Value += n; } public Box Self() => this; }
            static class Program { static int Main() => 0; static void Drop(Box box) { } }
            """);
        const string expected = "class Box\n\n  void Größer(int n)\n    changes its object\n\n  Box Self()\n    does not change its object\n"
            + "    lends its result from this: exclusively if the caller changes it, otherwise shared\n\n"
            + "class Program\n\n  static int Main()\n\n  static void Drop(Box box)\n    takes 'box'\n";

        var plain = SafeSharpCli.RunInShell(directory.Root, "contracts p.cs > plain");
        var dash = SafeSharpCli.RunInShell(directory.Root, "contracts p.cs -o - > dash");
        var file = SafeSharpCli.RunIn(directory.Root, "contracts", "p.cs", "-o", "file", "--diagnostics-format", "json");
        string elsewhere = Directory.CreateDirectory(directory.PathOf("elsewhere")).FullName;
        var absolute = SafeSharpCli.RunIn(elsewhere, "contracts", directory.PathOf("p.cs"), "-o", directory.PathOf("absolute"));

        Assert.All([plain, dash, file, absolute], r => Assert.Equal(0, r.ExitCode));
        Assert.All(["plain", "dash", "file", "absolute"], f => Assert.Equal(Encoding.UTF8.GetBytes(expected), File.ReadAllBytes(directory.PathOf(f))));
        Assert.StartsWith("p.cs(1,70): warning CS0219: ", plain.StandardError);
        Assert.Equal((plain.StandardError, ""), (dash.StandardError, file.StandardError));
        Assert.Equal("CS0219", Assert.Single(JsonReport.Parse(file.StandardOutput).Diagnostics).Code);
    }

    /// <summary>The same exit status and the same diagnostics as 'check', for an error of each kind, and no contracts.</summary>
    [Theory]
    [InlineData("static class Program { static int Main() => x; }", 1)]
    [InlineData(Rejected, 1)]
    [InlineData("sealed class C { } static class Program { static int Main() { var a = new C(); var b = a; var c = a; return 0; } }", 1)]
    [InlineData(null, 3)]
    public void Contracts_reports_what_check_reports(string? text, int exitCode)
    {
        using var directory = new TempDirectory();
        if (text is not null)
        {
            directory.Write("p.cs", text);
        }

        var check = SafeSharpCli.RunIn(directory.Root, "check", "p.cs");
        var contracts = SafeSharpCli.RunIn(directory.Root, "contracts", "p.cs");
        Assert.Equal((exitCode, "", check.StandardError), (contracts.ExitCode, contracts.StandardOutput, contracts.StandardError));
        Assert.Equal(exitCode, check.ExitCode);
        Assert.Contains("error", check.StandardError);

        var checkJson = SafeSharpCli.RunIn(directory.Root, "check", "p.cs", "--diagnostics-format", "json");
        var contractsJson = SafeSharpCli.RunIn(directory.Root, "contracts", "p.cs", "-o", "out", "--diagnostics-format", "json");
        Assert.Equal((exitCode, checkJson.StandardOutput, ""), (contractsJson.ExitCode, contractsJson.StandardOutput, contractsJson.StandardError));
        Assert.False(File.Exists(directory.PathOf("out")));
    }

    [Fact]
    public void Reports_a_missing_source_file()
    {
        using var directory = new TempDirectory();

        var result = SafeSharpCli.Run("check", directory.PathOf("missing.cs"), "--diagnostics-format", "json");

        Assert.Equal(3, result.ExitCode);
        Assert.Equal("SS001", Assert.Single(JsonReport.Parse(result.StandardOutput).Diagnostics).Code);
    }

    [Theory]
    [InlineData("emit-mir")]
    [InlineData("contracts")]
    [InlineData("emit-llvm")]
    [InlineData("build")]
    public void Every_output_command_enforces_the_subset_and_keeps_previous_output(string command)
    {
        using var directory = new TempDirectory();
        string source = directory.Write("p.cs", Rejected);
        string output = directory.Write("p.out", "previous");

        var result = SafeSharpCli.Run(command, source, "-o", output);

        Assert.Equal(1, result.ExitCode);
        Assert.Equal($"{source}(1,44): error SS100: not supported: C# syntax 'TryStatement'", result.StandardError.Trim());
        Assert.Equal("previous", File.ReadAllText(output));
        Assert.Equal(2, Directory.GetFileSystemEntries(directory.Root).Length);
    }

    [Fact]
    public void Replaces_previous_output_on_success()
    {
        using var directory = new TempDirectory();
        string source = directory.Write("p.cs", Valid);
        string output = directory.Write("p.exe", "previous");

        SafeSharpCli.Build(source, output, 0);

        Assert.Equal(42, NativeProgram.Execute(output).ExitCode);
        Assert.Equal(2, Directory.GetFileSystemEntries(directory.Root).Length);
    }

    [Fact]
    public void Fails_closed_when_the_configured_toolchain_is_unusable()
    {
        using var directory = new TempDirectory();
        string source = directory.Write("p.cs", Valid);

        string[] variables = HostTarget.IsWindows
            ? [NativeToolchain.LlvmVariable, NativeToolchain.MsvcVariable, NativeToolchain.WindowsSdkVariable]
            : [NativeToolchain.LlvmVariable, NativeToolchain.LinkerVariable];
        foreach (string variable in variables)
        {
            var result = SafeSharpCli.Run(e => e[variable] = directory.Root, "build", source, "-o", directory.PathOf("p.exe"));

            Assert.Equal(3, result.ExitCode);
            Assert.Contains("error SS300:", result.StandardError);
            Assert.Contains(variable, result.StandardError);
            Assert.Single(Directory.GetFileSystemEntries(directory.Root));
        }
    }

    [Fact]
    public void Ignores_linker_options_injected_through_the_environment()
    {
        HostTarget.RequireWindows("variables of link.exe; Linux has its own test");
        using var directory = new TempDirectory();
        string source = directory.Write("p.cs", Valid);

        var result = SafeSharpCli.Run(
            e => { e["LINK"] = "/INVALID-OPTION"; e["_LINK_"] = "missing.obj"; },
            "build", source, "-o", directory.PathOf("p.exe"));

        Assert.True(result.Succeeded, result.AllOutput);
    }

    /// <summary>
    /// If they reached the tools, COMPILER_PATH and GCC_EXEC_PREFIX would make gcc run a planted ld that fails,
    /// LD_LIBRARY_PATH would give opt and llc a planted libc++ that is not a library, and LD_RUN_PATH would add a RUNPATH.
    /// LD_PRELOAD names a real library that leaves a mark for every program that loads it: safesharp itself must load it,
    /// which shows that the variable works, and no tool may. LIBRARY_PATH is set too, but this test cannot tell whether
    /// it was removed: gcc on Ubuntu searches the system's folders before LIBRARY_PATH.
    /// </summary>
    [Fact]
    [SupportedOSPlatform("linux")]
    public void Ignores_tools_and_libraries_injected_through_the_environment_on_linux()
    {
        HostTarget.RequireLinux("variables of gcc, ld and the dynamic loader");
        using var directory = new TempDirectory();
        string source = directory.Write("p.cs", Valid);
        string planted = Directory.CreateDirectory(directory.PathOf("planted")).FullName;
        foreach (string file in new[] { "libc.so", "libc.a", "libm.so", "libc++.so.1", "libz.so.1", "Scrt1.o", "crti.o", "crtn.o", "crtbeginS.o" })
        {
            directory.Write($"planted/{file}", "not a library");
        }

        foreach (string program in new[] { "ld", "collect2", "as" })
        {
            directory.Write($"planted/{program}", "#!/bin/sh\nexit 1\n");
            File.SetUnixFileMode(directory.PathOf($"planted/{program}"), UnixFileMode.UserRead | UnixFileMode.UserExecute);
        }

        string marks = Directory.CreateDirectory(directory.PathOf("marks")).FullName;
        string preload = PreloadThatMarks(directory, marks);

        var result = SafeSharpCli.Run(
            e =>
            {
                e["LIBRARY_PATH"] = e["COMPILER_PATH"] = e["LD_LIBRARY_PATH"] = planted;
                e["GCC_EXEC_PREFIX"] = $"{planted}/";
                e["LD_RUN_PATH"] = planted;
                e["LD_PRELOAD"] = preload;
            },
            "build", source, "-o", directory.PathOf("p"));

        Assert.True(result.Succeeded, result.AllOutput);
        Assert.Equal(["safesharp"], Directory.GetFiles(marks).Select(Path.GetFileName).Order());
        Assert.Equal(42, NativeProgram.Execute(directory.PathOf("p")).ExitCode);
        GateTests.AssertLinuxExecutable(directory.PathOf("p"));
    }

    /// <summary>A shared library whose constructor creates a file named after the program that loads it.</summary>
    private static string PreloadThatMarks(TempDirectory directory, string marks)
    {
        string code = directory.Write("preload.c", """
            #define _GNU_SOURCE
            #include <errno.h>
            #include <fcntl.h>
            #include <stdio.h>
            #include <unistd.h>

            __attribute__((constructor)) static void mark(void)
            {
                char path[4096];
                if (snprintf(path, sizeof path, "%s/%s", MARKS, program_invocation_short_name) < (int)sizeof path)
                {
                    int file = open(path, O_WRONLY | O_CREAT, 0644);
                    if (file >= 0) close(file);
                }
            }

            """);
        string library = directory.PathOf("preload.so");
        var compiled = ProcessRunner.Run(
            "/usr/bin/gcc",
            ["-shared", "-fPIC", $"-DMARKS=\"{marks}\"", "-o", library, code],
            TimeSpan.FromMinutes(1),
            directory.Root,
            e => NativeBackend.LinuxEnvironment(e, directory.Root));
        Assert.True(compiled.Succeeded, compiled.AllOutput);
        return library;
    }

    /// <summary>
    /// ADR-0029, 2.4: without the variable, a compiler outside of the repository has no LLVM, whatever packs a .NET SDK or the NuGet
    /// cache has. The one in the repository takes the copy that the bootstrap checked.
    /// </summary>
    [Fact]
    public void Only_the_llvm_of_the_bootstrap_is_found()
    {
        using var directory = new TempDirectory();
        string source = directory.Write("p.cs", Valid);
        string copy = Directory.CreateDirectory(directory.PathOf("compiler")).FullName;
        foreach (string file in Directory.GetFiles(AppContext.BaseDirectory))
        {
            File.Copy(file, Path.Combine(copy, Path.GetFileName(file)));
        }

        string bootstrap = HostTarget.IsWindows ? NativeToolchain.WindowsBootstrap : NativeToolchain.LinuxBootstrap;
        string output = directory.PathOf(HostTarget.Executable("p"));
        var outside = ProcessRunner.Run(
            Path.Combine(copy, HostTarget.Executable("safesharp")), ["build", source, "-o", output], TimeSpan.FromMinutes(2), directory.Root,
            e => e.Remove(NativeToolchain.LlvmVariable), new UTF8Encoding(false));
        Assert.Equal(3, outside.ExitCode);
        Assert.Contains($"error SS300: {NativeToolchain.LlvmVariable} is not set; run {bootstrap}", outside.StandardError);
        Assert.False(File.Exists(output));

        var inside = SafeSharpCli.Run(e => e.Remove(NativeToolchain.LlvmVariable), "build", source, "-o", output);
        Assert.True(inside.Succeeded, inside.AllOutput);
        Assert.Equal(42, NativeProgram.Execute(output).ExitCode);
    }

    private const string Set = "<InvariantGlobalization>true</InvariantGlobalization>";

    /// <summary>ADR-0043: native programs always have the invariant culture. An ordinary project has that of the machine.</summary>
    [Theory]
    [InlineData(true, "a/p.csproj", "")]
    [InlineData(false, "a/p.csproj", Set)]
    [InlineData(false, "a/p.csproj", "<invariantglobalization> True </invariantglobalization>")]
    [InlineData(false, "a/p.csproj", "<InvariantGlobalization>$(Other)</InvariantGlobalization>")]
    [InlineData(true, "a/p.csproj", "<InvariantGlobalization>false</InvariantGlobalization>")]
    [InlineData(true, "a/p.csproj", "<!-- " + Set + " -->")]
    [InlineData(true, "a/p.csproj", Set + "<InvariantGlobalization>false</InvariantGlobalization>")]
    [InlineData(true, "a/b/p.csproj", "", "a/p.csproj", Set)] // The nearest one.
    [InlineData(false, "a/b/p.csproj", Set, "a/p.csproj", "")]
    [InlineData(false, "a/b/p.csproj", "", "a/b/q.csproj", Set)] // Nobody knows which one is meant.
    [InlineData(false, "a/p.csproj", "", "Directory.Build.props", Set)]
    [InlineData(false, "a/b/p.csproj", "", "a/b/Directory.Build.props", Set)]
    [InlineData(true, "a/p.csproj", "<InvariantGlobalization>false</InvariantGlobalization>", "Directory.Build.props", Set)]
    [InlineData(true, "a/p.csproj", "", "a/Directory.Build.props", "", "Directory.Build.props", Set)] // MSBuild takes only the nearest one.
    [InlineData(false, "a/p.csproj", "", "a/Directory.Build.props", "</PropertyGroup><Import Project='x' /><PropertyGroup>", "Directory.Build.props", Set)]
    [InlineData(false, "Directory.Build.props", "")] // No project.
    [InlineData(false, "a/p.csproj", "<")] // No XML.
    [InlineData(true, "a/p.csproj", "<PropertyGroup xmlns='http://schemas.microsoft.com/developer/msbuild/2003'></PropertyGroup>")]
    public void Warns_if_the_project_has_the_culture_of_the_machine(bool warns, params string[] files)
    {
        using var directory = new TempDirectory();
        Directory.CreateDirectory(directory.PathOf(Path.Combine("a", "b", "c")));
        for (int i = 0; i < files.Length; i += 2)
        {
            directory.Write(files[i], $"<Project Sdk=\"Microsoft.NET.Sdk\"><PropertyGroup>{files[i + 1]}</PropertyGroup></Project>");
        }

        string source = directory.Write("a/b/c/p.cs", """
            using System;
            static class Program
            {
                static void Main()
                {
                    Console.WriteLine("a".CompareTo("B"));
                    Console.WriteLine("a".ToUpper());
                }
            }
            """);

        var result = SafeSharpCli.Run("check", source);

        Assert.Equal(0, result.ExitCode);
        if (warns)
        {
            string line = Assert.Single(result.StandardError.Split('\n', StringSplitOptions.RemoveEmptyEntries));
            Assert.StartsWith($"{source}(6,27): warning SS104: on .NET, 'string.CompareTo(string?)' depends on the culture of the machine", line);
            Assert.Contains($"add '{Set}' to a 'PropertyGroup' of 'p.csproj'", line);
        }
        else
        {
            Assert.Equal("", result.AllOutput);
        }
    }

    [Fact]
    public void Warns_about_the_culture_only_where_it_is_used()
    {
        using var directory = new TempDirectory();
        directory.Write("p.csproj", "<Project />");
        Assert.Equal((0, ""), Check("using System; static class Program { static void Main() { Console.WriteLine(1 + \"a\".Trim()); } }"));
        Assert.Equal((1, false), Check("using System; static class Program { static void Main() { Console.WriteLine(\"a\".ToUpper()); throw null!; } }") is var (code, text) ? (code, text.Contains("SS104")) : default);

        (int, string) Check(string text) => SafeSharpCli.Run("check", directory.Write("p.cs", text)) is var result ? (result.ExitCode, result.AllOutput) : default;
    }

    [Fact]
    public void The_folder_of_the_bootstrap_belongs_to_the_nearest_repository()
    {
        using var directory = new TempDirectory();
        string compiler = Directory.CreateDirectory(directory.PathOf(Path.Combine("a", "b", "src", "bin"))).FullName;
        string outer = Directory.CreateDirectory(directory.PathOf(Path.Combine("a", "artifacts", "llvm", "10.0.12", "bin"))).FullName;
        Assert.Null(NativeToolchain.BootstrapFolder(compiler, "llvm"));

        directory.Write(Path.Combine("a", "SafeSharp.slnx"), "");
        Assert.Equal(outer, NativeToolchain.BootstrapFolder(compiler, "llvm"));

        directory.Write(Path.Combine("a", "b", "SafeSharp.slnx"), "");
        Assert.Null(NativeToolchain.BootstrapFolder(compiler, "llvm"));
    }

    /// <summary>
    /// opt and llc are scripts that print what LLVM prints. The first case passes discovery: the build fails later, when
    /// the scripts are used, and not because of the folder. Each other case changes one thing and must name it.
    /// </summary>
    [Theory]
    [InlineData("19.1.0", "19.1.0", true, null)]
    [InlineData("18.1.3", "19.1.0", true, "opt' reports 'LLVM version 18.1.3', not LLVM 19.1.0")]
    [InlineData("19.1.0", "19.1.1", true, "llc' reports 'LLVM version 19.1.1', not LLVM 19.1.0")]
    [InlineData("19.1.0", "19.1.0", false, "llc' does not include the x86-64 target")]
    [InlineData("missing", "19.1.0", true, "has no opt")]
    [InlineData("broken", "19.1.0", true, "opt' cannot be run (exit status 127): opt: error while loading shared libraries: libz.so.1: file too short")]
    [SupportedOSPlatform("linux")]
    public void Linux_checks_the_llvm_that_it_is_given(string opt, string llc, bool x86, string? error)
    {
        HostTarget.RequireLinux("the LLVM of the bootstrap");
        using var directory = new TempDirectory();
        string source = directory.Write("p.cs", Valid);
        string llvm = Directory.CreateDirectory(directory.PathOf("llvm")).FullName;
        string targets = x86 ? "    x86     - 32-bit X86: Pentium-Pro and above\\n    x86-64  - 64-bit X86: EM64T and AMD64\\n" : "    x86     - 32-bit X86: Pentium-Pro and above\\n";
        foreach (var (tool, version) in new[] { ("opt", opt), ("llc", llc) })
        {
            string script = version switch
            {
                "missing" => "",
                "broken" => "#!/bin/sh\necho 'opt: error while loading shared libraries: libz.so.1: file too short' >&2\nexit 127\n",
                _ => $"#!/bin/sh\nprintf 'LLVM (http://llvm.org/):\\n  LLVM version {version}\\n  Optimized build.\\n\\n  Registered Targets:\\n{targets}'\n",
            };
            if (script.Length > 0)
            {
                directory.Write($"llvm/{tool}", script);
                File.SetUnixFileMode(directory.PathOf($"llvm/{tool}"), UnixFileMode.UserRead | UnixFileMode.UserExecute);
            }
        }

        var result = SafeSharpCli.Run(e => e[NativeToolchain.LlvmVariable] = llvm, "build", source, "-o", directory.PathOf("p"));

        Assert.Equal(3, result.ExitCode);
        Assert.Contains("error SS300: ", result.StandardError);
        if (error is null)
        {
            Assert.DoesNotContain(NativeToolchain.LlvmVariable, result.StandardError);
        }
        else
        {
            Assert.Contains($"error SS300: {NativeToolchain.LlvmVariable}: ", result.StandardError);
            Assert.Contains(error, result.StandardError);
        }

        Assert.False(File.Exists(directory.PathOf("p")));
    }

    [Fact]
    public void Linux_llvm_folder_must_be_an_absolute_path()
    {
        HostTarget.RequireLinux("the LLVM of the bootstrap");
        using var directory = new TempDirectory();
        string source = directory.Write("p.cs", Valid);
        const string relative = "artifacts/llvm-linux-x64/10.0.12/bin";

        var result = SafeSharpCli.Run(e => e[NativeToolchain.LlvmVariable] = relative, "build", source, "-o", directory.PathOf("p"));

        Assert.Equal(3, result.ExitCode);
        Assert.Contains($"error SS300: {NativeToolchain.LlvmVariable} must be an absolute path: '{relative}'", result.StandardError);
    }

    [Theory]
    [InlineData("x86_64-alpine-linux-musl")]
    [InlineData("x86_64-redhat-linux")]
    [InlineData("aarch64-linux-gnu")]
    [SupportedOSPlatform("linux")]
    public void Linux_rejects_linkers_of_untested_systems(string machine)
    {
        HostTarget.RequireLinux("the GCC driver");
        using var directory = new TempDirectory();
        string source = directory.Write("p.cs", Valid);
        string linker = directory.Write("gcc", $"#!/bin/sh\necho {machine}\n");
        File.SetUnixFileMode(linker, UnixFileMode.UserRead | UnixFileMode.UserExecute);

        var result = SafeSharpCli.Run(e => e[NativeToolchain.LinkerVariable] = linker, "build", source, "-o", directory.PathOf("p"));

        Assert.Equal(3, result.ExitCode);
        Assert.Contains($"error SS300: the GCC driver '{linker}' targets '{machine}', but only x86_64-linux-gnu", result.StandardError);
        Assert.Equal(2, Directory.GetFileSystemEntries(directory.Root).Length);
    }

    [Fact]
    public void Linux_linker_must_be_an_absolute_path()
    {
        HostTarget.RequireLinux("the GCC driver");
        using var directory = new TempDirectory();
        string source = directory.Write("p.cs", Valid);

        var result = SafeSharpCli.Run(e => e[NativeToolchain.LinkerVariable] = "gcc", "build", source, "-o", directory.PathOf("p"));

        Assert.Equal(3, result.ExitCode);
        Assert.Contains($"error SS300: {NativeToolchain.LinkerVariable} must be an absolute path: 'gcc'", result.StandardError);
    }

    /// <summary>
    /// ADR-0029, 2.17. The linker is gcc with one more object. The control only adds a function; the other object calls
    /// tmpnam, for which glibc asks ld to print a warning. ld would write the executable all the same, and the command
    /// would drop the warning.
    /// </summary>
    [Theory]
    [InlineData("int added(void) { return 0; }", false)]
    [InlineData("#include <stdio.h>\nchar *added(char *name) { return tmpnam(name); }", true)]
    [SupportedOSPlatform("linux")]
    public void Linux_warnings_of_the_linker_are_errors(string added, bool warns)
    {
        HostTarget.RequireLinux("GNU ld");
        using var directory = new TempDirectory();
        string source = directory.Write("p.cs", Valid);
        string code = directory.Write("added.c", $"{added}\n");
        string objectFile = LinuxRuntimeTests.Gcc(directory, ["-c", "-fPIC", "-o", directory.PathOf("added.o"), code]);
        string linker = directory.Write("linker", $"#!/bin/sh\nexec /usr/bin/gcc \"$@\" '{objectFile}'\n");
        File.SetUnixFileMode(linker, UnixFileMode.UserRead | UnixFileMode.UserExecute);
        string output = directory.PathOf("p");

        var result = SafeSharpCli.Run(e => e[NativeToolchain.LinkerVariable] = linker, "build", source, "-o", output);

        Assert.Equal((warns ? 3 : 0, !warns), (result.ExitCode, File.Exists(output)));
        if (warns)
        {
            Assert.StartsWith("error SS300: linker failed with exit code 1: ", result.StandardError);
            Assert.Contains("tmpnam", result.StandardError);
        }
    }

    [Fact]
    public void Output_is_deterministic()
    {
        using var directory = new TempDirectory();
        string source = Path.Combine(AppContext.BaseDirectory, "fixtures", "differential", "m1", "short_circuit.cs");

        byte[] Produce(string name, params string[] command)
        {
            string output = directory.PathOf(name);
            var result = SafeSharpCli.Run([command[0], source, "-o", output, .. command[1..]]);
            Assert.True(result.Succeeded, result.AllOutput);
            return File.ReadAllBytes(output);
        }

        string[][] commands = [["emit-mir"], ["emit-llvm"], ["build", "--opt", "0"], ["build", "--opt", "3"]];
        Assert.All(commands, command => Assert.Equal(Produce("first", command), Produce("second", command)));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(3)]
    public void Infinite_loops_are_preserved(int optimization)
    {
        using var directory = new TempDirectory();
        string source = directory.Write("p.cs", """
            static class Program
            {
                static void Spin(bool b) { while (b) { } }
                static int Main() { Spin(true); return 1; }
            }
            """);
        string executable = SafeSharpCli.Build(source, directory.PathOf("p.exe"), optimization);

        Assert.True(NativeProgram.Execute(executable, TimeSpan.FromSeconds(2)).TimedOut);
    }
}

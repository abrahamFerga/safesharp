using System.Runtime.Versioning;
using SafeSharp.Backend.LLVM;

namespace SafeSharp.IntegrationTests;

public class CliTests
{
    private const string Valid = "static class Program { static int Main() { return 42; } }";
    private const string Rejected = "static class Program { static int Main() { throw null!; } }";

    [Fact]
    public void Prints_version_and_help()
    {
        Assert.Equal((0, "0.1.0-m6"), (SafeSharpCli.Run("--version").ExitCode, SafeSharpCli.Run("--version").AllOutput));
        Assert.Equal(0, SafeSharpCli.Run("--help").ExitCode);
        Assert.Equal(2, SafeSharpCli.Run().ExitCode);
    }

    [Theory]
    [InlineData("compile", "p.cs")]
    [InlineData("check")]
    [InlineData("check", "p.cs", "q.cs")]
    [InlineData("check", "p.cs", "-o", "p.exe")]
    [InlineData("check", "p.cs", "--opt", "3")]
    [InlineData("check", "p.cs", "--diagnostics-format", "xml")]
    [InlineData("build", "p.cs")]
    [InlineData("build", "p.cs", "-o")]
    [InlineData("build", "p.cs", "-o", "p.cs")]
    [InlineData("build", "p.cs", "-o", "p.exe", "-o", "q.exe")]
    [InlineData("build", "p.cs", "-o", "p.exe", "--opt", "2")]
    [InlineData("build", "p.cs", "-o", "p.exe", "--unsafe")]
    public void Rejects_invalid_usage(params string[] arguments)
    {
        var result = SafeSharpCli.Run(arguments);

        Assert.Equal(2, result.ExitCode);
        Assert.StartsWith("safesharp: ", result.StandardError);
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
    [InlineData("emit-llvm")]
    [InlineData("build")]
    public void Every_output_command_enforces_the_subset_and_keeps_previous_output(string command)
    {
        using var directory = new TempDirectory();
        string source = directory.Write("p.cs", Rejected);
        string output = directory.Write("p.out", "previous");

        var result = SafeSharpCli.Run(command, source, "-o", output);

        Assert.Equal(1, result.ExitCode);
        Assert.Equal($"{source}(1,44): error SS100: not supported: C# syntax 'ThrowStatement'", result.StandardError.Trim());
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

    [Fact]
    public void Linux_needs_the_checked_llvm_of_the_bootstrap()
    {
        HostTarget.RequireLinux("Windows also finds LLVM in the packs of the .NET SDK");
        using var directory = new TempDirectory();
        string source = directory.Write("p.cs", Valid);

        var result = SafeSharpCli.Run(e => e.Remove(NativeToolchain.LlvmVariable), "build", source, "-o", directory.PathOf("p"));

        Assert.Equal(3, result.ExitCode);
        Assert.Contains($"error SS300: {NativeToolchain.LlvmVariable} is not set; run {NativeToolchain.LinuxBootstrap}", result.StandardError);
        Assert.Single(Directory.GetFileSystemEntries(directory.Root));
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

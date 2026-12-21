using SafeSharp.Backend.LLVM;
using SafeSharp.Cli;

namespace SafeSharp.IntegrationTests;

/// <summary>Counterexamples and test gaps found by the independent M1 review.</summary>
public class ReviewRegressionTests
{
    private const string Valid = ReviewAssert.Valid;

    [Theory]
    [InlineData("libcmt.lib")]
    [InlineData("libucrt.lib")]
    [InlineData("libvcruntime.lib")]
    [InlineData("kernel32.lib")]
    public void Libraries_in_the_current_directory_are_not_linked(string library)
    {
        HostTarget.RequireWindows("libraries of link.exe; ADR-0015 step 7 plants those of Linux");
        using var directory = new TempDirectory();
        directory.Write("p.cs", Valid);
        directory.Write(library, "not a library");

        var result = SafeSharpCli.RunIn(directory.Root, "build", "p.cs", "-o", "p.exe");

        Assert.True(result.Succeeded, result.AllOutput);
        Assert.Equal(42, NativeProgram.Execute(directory.PathOf("p.exe")).ExitCode);
    }

    [Theory]
    [InlineData("build", "p.cs", "-o", "")]
    [InlineData("build", "", "-o", "p.exe")]
    [InlineData("check", "")]
    public void Empty_paths_are_invalid_usage(params string[] arguments)
    {
        var result = SafeSharpCli.Run(arguments);

        Assert.Equal(2, result.ExitCode);
        Assert.StartsWith("safesharp: ", result.StandardError);
    }

    [Fact]
    public void Source_cannot_be_overwritten_through_an_equivalent_path()
    {
        HostTarget.RequireWindows(@"the \\?\ spelling of a path; ADR-0015 step 7 adds the spellings of Linux");
        using var directory = new TempDirectory();
        string source = directory.Write("p.cs", Valid);

        var result = SafeSharpCli.Run("emit-mir", source, "-o", $@"\\?\{source}");

        Assert.Equal(3, result.ExitCode);
        Assert.Equal(Valid, File.ReadAllText(source));
        Assert.Single(Directory.GetFileSystemEntries(directory.Root));
    }

    [Fact]
    public void Unusable_tools_are_toolchain_errors()
    {
        using var directory = new TempDirectory();
        string source = directory.Write("p.cs", Valid);
        directory.Write(HostTarget.Executable("opt"), "not a program");
        directory.Write(HostTarget.Executable("llc"), "not a program");

        var result = SafeSharpCli.Run(e => e[NativeToolchain.LlvmVariable] = directory.Root, "build", source, "-o", directory.PathOf("p.exe"));

        Assert.Equal(3, result.ExitCode);
        Assert.Contains("error SS300:", result.StandardError);
    }

    [Fact]
    public void Processes_that_leave_their_output_open_are_bounded_by_the_timeout()
    {
        HostTarget.RequireWindows("starts cmd; ADR-0015 step 7 adds the version with /bin/sh");
        string shell = Environment.GetEnvironmentVariable("ComSpec")!;
        var clock = System.Diagnostics.Stopwatch.StartNew();

        var result = ProcessRunner.Run(shell, ["/d", "/c", "start /b ping -n 90 127.0.0.1"], TimeSpan.FromSeconds(2));

        Assert.True(result.TimedOut);
        Assert.InRange(clock.Elapsed, TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(60));
    }

    /// <summary>
    /// 2^31 * 1000 iterations finish only if the optimizer replaces the loops with their result. The program writes the
    /// result, -1000, because a Linux exit status has only 8 bits (ADR-0015).
    /// </summary>
    [Fact]
    public void Optimization_level_3_runs_the_optimizer()
    {
        using var directory = new TempDirectory();
        string source = directory.Write("p.cs", """
            using System;
            static class Program
            {
                static int Main()
                {
                    int total = 0;
                    int outer = 0;
                    while (outer < 1000)
                    {
                        int inner = 0;
                        while (inner < 2147483647) { inner = inner + 1; total = total + 1; }
                        outer = outer + 1;
                    }
                    Console.WriteLine(total);
                    return 0;
                }
            }
            """);

        var run = NativeProgram.Execute(SafeSharpCli.Build(source, directory.PathOf("p.exe"), 3));

        Assert.Equal((0, $"{unchecked(int.MaxValue * 1000)}{HostTarget.LineEnd}", ""), (run.ExitCode, run.StandardOutput, run.StandardError));
    }

    [Fact]
    public void Builds_leave_no_temporary_files()
    {
        using var directory = new TempDirectory();
        string source = directory.Write("p.cs", Valid);
        string temporary = Directory.CreateDirectory(directory.PathOf("temp")).FullName;

        // .NET on Linux and gcc only read TMPDIR.
        var result = HostTarget.IsWindows
            ? SafeSharpCli.Run(e => e["TMP"] = e["TEMP"] = temporary, "build", source, "-o", directory.PathOf("p.exe"), "--opt", "3")
            : SafeSharpCli.Run(e => e["TMPDIR"] = temporary, "build", source, "-o", directory.PathOf("p"), "--opt", "3");

        Assert.True(result.Succeeded, result.AllOutput);
        Assert.Empty(Directory.GetFileSystemEntries(temporary));
    }

    [Fact]
    public void A_failure_after_partial_output_publishes_nothing()
    {
        using var directory = new TempDirectory();
        string output = directory.Write("p.exe", "previous");

        Assert.Throws<ToolchainException>(() => CliApplication.Publish(output, path =>
        {
            File.WriteAllText(path, "partial");
            throw new ToolchainException("failed");
        }));

        Assert.Equal("previous", File.ReadAllText(output));
        Assert.Single(Directory.GetFileSystemEntries(directory.Root));
    }
}

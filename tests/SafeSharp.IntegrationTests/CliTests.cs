using SafeSharp.Backend.LLVM;

namespace SafeSharp.IntegrationTests;

public class CliTests
{
    private const string Valid = "static class Program { static int Main() { return 42; } }";
    private const string Rejected = "static class Program { static int Main() { return 84 / 2; } }";

    [Fact]
    public void Prints_version_and_help()
    {
        Assert.Equal((0, "0.1.0-m3"), (SafeSharpCli.Run("--version").ExitCode, SafeSharpCli.Run("--version").AllOutput));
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
        Assert.Equal($"{source}(1,51): error SS100: not supported: C# syntax 'DivideExpression'", result.StandardError.Trim());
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

        foreach (string variable in new[] { NativeToolchain.LlvmVariable, NativeToolchain.MsvcVariable, NativeToolchain.WindowsSdkVariable })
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
        using var directory = new TempDirectory();
        string source = directory.Write("p.cs", Valid);

        var result = SafeSharpCli.Run(
            e => { e["LINK"] = "/INVALID-OPTION"; e["_LINK_"] = "missing.obj"; },
            "build", source, "-o", directory.PathOf("p.exe"));

        Assert.True(result.Succeeded, result.AllOutput);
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

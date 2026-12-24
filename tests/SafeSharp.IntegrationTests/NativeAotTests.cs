using System.Collections.Concurrent;
using System.Text;
using SafeSharp.Backend.LLVM;

namespace SafeSharp.IntegrationTests;

/// <summary>
/// Native AOT, the third target (ADR-0029, 2.5 and 2.6): .NET compiled ahead of time, with a collector. Every program that the tests
/// run on .NET gives the same output and status here, and its compiler has no warning about it. Skipped without
/// <see cref="Variable"/>=1, because it needs packages that nothing else needs; a job of its own runs it each night.
/// </summary>
public class NativeAotTests
{
    private const string Variable = "SAFESHARP_NATIVE_AOT";

    [Fact]
    public void Fixtures_and_examples_behave_as_on_dotnet()
    {
        Require();
        var programs = Fixture.Load("differential").Values.Where(f => f.RunsOn(Fixture.HostPlatform))
            .Select(f => (Name: f.Id, f.SourcePath, f.Input, Output: f.ExpectedOutput, Status: f.ExpectedExitCode!.Value))
            .Concat(GateTests.Examples.Select(row => row.Data).Select(e =>
            {
                string source = Path.Combine(AppContext.BaseDirectory, "examples", e.Item1);
                return (Name: e.Item1, SourcePath: source, Input: GateTests.ReadIfExists(Path.ChangeExtension(source, ".input.txt")), Output: GateTests.ReadIfExists(Path.ChangeExtension(source, ".output.txt")), Status: e.Item2);
            }))
            .ToArray();
        Assert.True(programs.Length > 300, $"only {programs.Length} programs");

        Compare(programs, p => (p.Name, p.SourcePath), (program, executable) =>
        {
            var run = NativeProgram.Run(executable, [], NativeProgram.TimeLimit, input: NativeProgram.ToBytes(program.Input));

            // An exit status has 8 bits on Linux.
            int status = HostTarget.IsWindows ? program.Status : program.Status & 0xFF;
            return (run.ExitCode, run.StandardOutput, run.StandardError, run.TimedOut) == (status, program.Output, "", false)
                ? null
                : $"{run.ExitCode} instead of {status}, '{run.StandardOutput}' instead of '{program.Output}', {run.StandardError}";
        });
    }

    /// <summary>The status differs by host: Native AOT aborts. The exception is that of .NET, and so is the output before it.</summary>
    [Fact]
    public void Failures_are_the_exceptions_of_dotnet()
    {
        Require();
        var fixtures = Fixture.Load("failing").Values.Where(f => f.RunsOn(Fixture.HostPlatform)).ToArray();
        Assert.True(fixtures.Length > 150, $"only {fixtures.Length} programs");

        Compare(fixtures, f => (f.Id, f.SourcePath), (fixture, executable) =>
        {
            var run = NativeProgram.Run(executable, [], NativeProgram.TimeLimit, input: NativeProgram.ToBytes(fixture.Input));
            return !run.TimedOut && run.ExitCode != 0 && run.StandardOutput == fixture.ExpectedOutput
                && (run.StandardError.StartsWith($"Unhandled exception. {fixture.ManagedException}: ", StringComparison.Ordinal)
                    || run.StandardError.StartsWith($"Unhandled Exception: {fixture.ManagedException}: ", StringComparison.Ordinal))
                ? null
                : $"{run.ExitCode}, '{run.StandardOutput}', {run.StandardError}";
        });
    }

    [Fact]
    public void The_json_tool_gives_the_expected_output_in_every_case()
    {
        Require();
        string example = Path.Combine(AppContext.BaseDirectory, "examples", "v01");
        Compare([example], e => ("v01", Path.Combine(e, "JsonFormat")), (_, executable) =>
        {
            var differences = new StringBuilder();
            foreach (var (name, input, expected, status) in FlagshipTests.Cases(example))
            {
                var run = NativeProgram.Run(executable, [], NativeProgram.TimeLimit, input: input);
                if ((run.ExitCode, run.StandardError, run.StandardOutput.ReplaceLineEndings("\n")) != (status, "", expected))
                {
                    differences.Append($"{name}: status {run.ExitCode}, {run.StandardError}{run.StandardOutput}\n");
                }
            }

            return differences.Length == 0 ? null : differences.ToString();
        });
    }

    private static void Require() =>
        Assert.SkipUnless(Environment.GetEnvironmentVariable(Variable) == "1", $"Native AOT: set {Variable}=1; a workflow does it each night");

    /// <summary>Builds and runs each program. <paramref name="run"/> returns a difference, or null.</summary>
    private static void Compare<T>(IEnumerable<T> programs, Func<T, (string Name, string Source)> describe, Func<T, string, string?> run)
    {
        string project = Project.Value;
        var differences = new ConcurrentBag<string>();
        Load.ForEach(programs, program =>
        {
            var (name, source) = describe(program);
            using var directory = new TempDirectory();

            // Two builds in one folder would disturb each other. Only the restored packages are shared.
            string output = directory.PathOf("out");
            var build = ProcessRunner.Run(
                ManagedOracle.DotNet,
                [
                    "publish", project, "--no-restore", "-c", "Release", "-r", HostTarget.IsWindows ? "win-x64" : "linux-x64", "-nodeReuse:false", "--tl:off",
                    $"-p:SafeSharpSource={source}", $"-p:SafeSharpCore={ManagedOracle.Core}", $"-p:IntermediateOutputPath={directory.PathOf("obj")}/",
                    $"-p:OutputPath={directory.PathOf("bin")}/", "-o", output,
                ],
                TimeSpan.FromMinutes(5));
            string? difference = !build.Succeeded || build.AllOutput.Contains(" IL", StringComparison.Ordinal)
                ? build.AllOutput
                : run(program, Path.Combine(output, HostTarget.Executable("program")));
            if (difference != null)
            {
                differences.Add($"{name}: {difference}");
            }
        });
        Assert.True(differences.IsEmpty, string.Join("\n\n", differences.Order(StringComparer.Ordinal)));
    }

    /// <summary>The project of <c>tools/native-aot</c>, with the packages of its lock file.</summary>
    private static readonly Lazy<string> Project = new(() =>
    {
        var folder = new DirectoryInfo(AppContext.BaseDirectory);
        while (!File.Exists(Path.Combine(folder.FullName, "SafeSharp.slnx")))
        {
            folder = folder.Parent ?? throw new InvalidOperationException("The tests are not in the repository.");
        }

        string project = Path.Combine(folder.FullName, "tools", "native-aot", "native-aot.csproj");
        var restore = ProcessRunner.Run(ManagedOracle.DotNet, ["restore", project, "--locked-mode"], TimeSpan.FromMinutes(10));
        return restore.Succeeded ? project : throw new InvalidOperationException(restore.AllOutput);
    });
}

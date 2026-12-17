using System.Collections.Concurrent;
using System.Text.Json;
using SafeSharp.Backend.LLVM;

namespace SafeSharp.IntegrationTests;

/// <param name="IsConservative">Sound and accepted by Rust, but rejected by the lexical rules of ADR-0006.</param>
internal sealed record Fixture(
    string Id,
    string Stage,
    string CsharpExpected,
    string SafeSharpExpected,
    string ExpectedReason,
    int? ExpectedExitCode,
    string? Diagnostic,
    int? DiagnosticLine,
    string? DiagnosticConstruct,
    string? RustExpected,
    bool IsConservative)
{
    public required string SourcePath { get; init; }

    public static IReadOnlyDictionary<string, Fixture> Load(string kind)
    {
        string root = Path.Combine(AppContext.BaseDirectory, "fixtures", kind);
        var fixtures = Directory.GetFiles(root, "*.json", SearchOption.AllDirectories).Select(Parse).ToDictionary(f => f.Id);
        int sources = Directory.GetFiles(root, "*.cs", SearchOption.AllDirectories).Length;
        return sources == fixtures.Count
            ? fixtures
            : throw new InvalidOperationException($"{kind}: {sources} sources but {fixtures.Count} metadata files.");
    }

    private static Fixture Parse(string metadataPath)
    {
        using var metadata = JsonDocument.Parse(File.ReadAllText(metadataPath));
        var root = metadata.RootElement;
        string Text(string name) => root.GetProperty(name).GetString()!;
        var fixture = new Fixture(
            Text("id"),
            Text("stage"),
            Text("csharpExpected"),
            Text("safeSharpExpected"),
            Text("expectedReason"),
            root.TryGetProperty("expectedExitCode", out var exitCode) ? exitCode.GetInt32() : null,
            root.TryGetProperty("diagnostic", out var diagnostic) ? diagnostic.GetString() : null,
            root.TryGetProperty("diagnosticLine", out var line) ? line.GetInt32() : null,
            root.TryGetProperty("diagnosticConstruct", out var construct) ? construct.GetString() : null,
            root.TryGetProperty("rustExpected", out var rust) ? rust.GetString() : null,
            root.TryGetProperty("conservative", out var conservative) && conservative.GetBoolean())
        {
            SourcePath = Path.ChangeExtension(metadataPath, ".cs"),
        };
        return fixture.Id == Path.GetFileNameWithoutExtension(metadataPath)
            ? fixture
            : throw new InvalidOperationException($"{metadataPath}: id does not match the file name.");
    }
}

/// <summary>Runs every fixture of a kind in parallel on first use; each test case then reports its own result.</summary>
internal sealed class FixtureRun<TResult>(IReadOnlyDictionary<string, Fixture> fixtures, Func<Fixture, TResult> run)
{
    private readonly Lazy<ConcurrentDictionary<string, TResult>> _results = new(() =>
    {
        var results = new ConcurrentDictionary<string, TResult>();
        Parallel.ForEach(
            fixtures.Values,
            new ParallelOptions { MaxDegreeOfParallelism = Math.Max(1, Environment.ProcessorCount / 2) },
            fixture => results[fixture.Id] = run(fixture));
        return results;
    });

    public Fixture Fixture(string id) => fixtures[id];

    public TResult Result(string id) => _results.Value[id];
}

public class DifferentialFixtureTests
{
    private static readonly IReadOnlyDictionary<string, Fixture> Fixtures = Fixture.Load("differential");

    private static readonly FixtureRun<DifferentialResult> Run =
        new(Fixtures, f => DifferentialResult.Run(f.SourcePath));

    public static TheoryData<string> Ids => [.. Fixtures.Keys.Order(StringComparer.Ordinal)];

    [Theory]
    [MemberData(nameof(Ids))]
    public void Managed_and_native_builds_agree(string id)
    {
        var fixture = Run.Fixture(id);
        Assert.Equal(("accept", "accept"), (fixture.CsharpExpected, fixture.SafeSharpExpected));

        string expected = $"exit {fixture.ExpectedExitCode}, output ''";
        Assert.Equal(new DifferentialResult(expected, expected, expected), Run.Result(id));
    }
}

public class NegativeFixtureTests
{
    private static readonly IReadOnlyDictionary<string, Fixture> Fixtures = Fixture.Load("negative");

    private static readonly FixtureRun<NegativeResult> Run = new(Fixtures, Execute);

    public static TheoryData<string> Ids => [.. Fixtures.Keys.Order(StringComparer.Ordinal)];

    [Theory]
    [MemberData(nameof(Ids))]
    public void Is_rejected_for_the_intended_reason(string id)
    {
        var fixture = Run.Fixture(id);
        var result = Run.Result(id);

        // The official compiler decides whether the source is C#, so a typo cannot pass as a subset rejection.
        if (fixture.CsharpExpected == "accept")
        {
            Assert.True(result.CSharp.Succeeded, result.CSharp.AllOutput);
        }
        else
        {
            Assert.Equal("reject", fixture.CsharpExpected);
            Assert.False(result.CSharp.Succeeded);
            Assert.Contains($"error {fixture.Diagnostic}:", result.CSharp.AllOutput);
        }

        Assert.Equal("reject", fixture.SafeSharpExpected);
        Assert.Equal(1, result.SafeSharp.ExitCode);
        var errors = JsonReport.Parse(result.SafeSharp.StandardOutput).Diagnostics.Where(d => d.Severity == "error").ToArray();
        Assert.NotEmpty(errors);
        Assert.All(errors, e => Assert.Equal(fixture.Diagnostic, e.Code));
        Assert.Equal(fixture.DiagnosticLine, errors[0].StartLine ?? 0);
        if (fixture.Diagnostic == "SS100")
        {
            // SS100 covers every unsupported construct, so the code alone does not prove the reason.
            Assert.Equal($"not supported: {fixture.DiagnosticConstruct}", errors[0].Message);
        }

        Assert.Empty(result.Artifacts);
    }

    private static NegativeResult Execute(Fixture fixture)
    {
        using var directory = new TempDirectory();
        var csharp = ManagedOracle.Compile(fixture.SourcePath, directory.PathOf("managed.dll"));

        string output = Directory.CreateDirectory(directory.PathOf("native")).FullName;
        var safeSharp = SafeSharpCli.RunInProcess(
            "build", fixture.SourcePath, "-o", Path.Combine(output, "program.exe"), "--diagnostics-format", "json");
        return new NegativeResult(csharp, safeSharp, Directory.GetFileSystemEntries(output));
    }

    private sealed record NegativeResult(ProcessResult CSharp, ProcessResult SafeSharp, string[] Artifacts);
}

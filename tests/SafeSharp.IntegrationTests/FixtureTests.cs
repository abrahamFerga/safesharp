using System.Collections.Concurrent;
using System.Text.Json;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using SafeSharp.Backend.LLVM;

namespace SafeSharp.IntegrationTests;

/// <param name="IsConservative">Sound and accepted by Rust, but rejected by a rule that the specification documents as stricter than Rust.</param>
/// <param name="IsPermissive">Rejected by Rust, but sound and accepted because SafeSharp borrows less early, as the decision records say.</param>
/// <param name="ManagedException">The type of the exception that ends the program on .NET.</param>
/// <param name="NativeFailure">The message of the native program when it fails.</param>
/// <param name="Input">What the program can read.</param>
/// <param name="ExpectedOutput">
/// Everything that it writes, also before a failure. "\r\n" in the metadata is the host's line end, as WriteLine writes
/// it; a lone "\n" stays. That is right only while no fixture writes a carriage return itself (ADR-0015), which
/// <see cref="FixtureRuleTests"/> checks.
/// </param>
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
    bool IsConservative,
    bool IsPermissive,
    string? ManagedException,
    string? NativeFailure,
    string Input,
    string ExpectedOutput)
{
    /// <summary>The hosts whose tests run the fixture.</summary>
    public static readonly IReadOnlyList<string> AllPlatforms = ["windows", "linux"];

    /// <summary>The name of this host in <see cref="Platforms"/>.</summary>
    public static string HostPlatform => HostTarget.IsWindows ? "windows" : "linux";

    /// <summary>A file, or a folder with a program of several files (ADR-0032).</summary>
    public required string SourcePath { get; init; }

    /// <summary>The file of the expected diagnostic in a folder, with '/'. Null if the fixture is one file.</summary>
    public string? DiagnosticFile { get; init; }

    /// <summary>
    /// The hosts on which the fixture applies, from "platforms" in its metadata; every host if it has none. On other hosts
    /// its tests are skipped with the reason, never counted as passed (ADR-0015).
    /// </summary>
    public IReadOnlyList<string> Platforms { get; init; } = AllPlatforms;

    public bool RunsOn(string platform) => Platforms.Contains(platform);

    /// <summary>Skips the current test on a host that the fixture does not apply to.</summary>
    public Fixture RequireHost()
    {
        if (!RunsOn(HostPlatform))
        {
            Assert.Skip($"{Id} applies to {string.Join(" and ", Platforms)} only: {ExpectedReason}");
        }

        return this;
    }

    public static IReadOnlyDictionary<string, Fixture> Load(string kind)
    {
        string root = Path.Combine(AppContext.BaseDirectory, "fixtures", kind);
        var fixtures = Directory.GetFiles(root, "*.json", SearchOption.AllDirectories).Select(Parse).ToDictionary(f => f.Id);
        string[] folders = [.. fixtures.Values.Select(f => f.SourcePath).Where(Directory.Exists).Select(f => f + Path.DirectorySeparatorChar)];
        int sources = folders.Length + Directory.GetFiles(root, "*.cs", SearchOption.AllDirectories)
            .Count(f => !folders.Any(folder => f.StartsWith(folder, StringComparison.Ordinal)));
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
            root.TryGetProperty("conservative", out var conservative) && conservative.GetBoolean(),
            root.TryGetProperty("permissive", out var permissive) && permissive.GetBoolean(),
            root.TryGetProperty("managedException", out var managed) ? managed.GetString() : null,
            root.TryGetProperty("nativeFailure", out var native) ? native.GetString() : null,
            root.TryGetProperty("input", out var input) ? input.GetString()! : "",
            root.TryGetProperty("expectedOutput", out var output) ? output.GetString()!.Replace("\r\n", HostTarget.LineEnd, StringComparison.Ordinal) : "")
        {
            SourcePath = Path.ChangeExtension(metadataPath, null) is var folder && Directory.Exists(folder) ? folder : Path.ChangeExtension(metadataPath, ".cs"),
            DiagnosticFile = root.TryGetProperty("diagnosticFile", out var file) ? file.GetString() : null,
            Platforms = root.TryGetProperty("platforms", out var platforms) ? ParsePlatforms(metadataPath, platforms) : AllPlatforms,
        };
        return fixture.Id == Path.GetFileNameWithoutExtension(metadataPath)
            ? fixture
            : throw new InvalidOperationException($"{metadataPath}: id does not match the file name.");
    }

    /// <summary>A misspelled host would skip the fixture everywhere, so only the known names are accepted.</summary>
    private static string[] ParsePlatforms(string metadataPath, JsonElement platforms)
    {
        string[] names = [.. platforms.EnumerateArray().Select(p => p.GetString()!)];
        return names.Length > 0 && names.All(AllPlatforms.Contains) && names.Distinct().Count() == names.Length
            ? names
            : throw new InvalidOperationException($"{metadataPath}: \"platforms\" must list some of {string.Join(", ", AllPlatforms)}.");
    }
}

/// <summary>Runs every fixture of a kind in parallel on first use; each test case then reports its own result.</summary>
internal sealed class FixtureRun<TResult>(IReadOnlyDictionary<string, Fixture> fixtures, Func<Fixture, TResult> run)
{
    private readonly Lazy<ConcurrentDictionary<string, Lazy<TResult>>> _results = new(() =>
    {
        var results = new ConcurrentDictionary<string, Lazy<TResult>>();
        Load.ForEach(fixtures.Values.Where(f => f.RunsOn(SafeSharp.IntegrationTests.Fixture.HostPlatform)), fixture =>
        {
            var result = results.GetOrAdd(fixture.Id, _ => new Lazy<TResult>(() => run(fixture)));
            try
            {
                _ = result.Value;
            }
            catch (Exception)
            {
                // Lazy keeps the exception, so that only the test of this fixture fails with it.
            }
        });
        return results;
    });

    /// <summary>Skips the test on a host that the fixture does not apply to; see <see cref="Fixture.Platforms"/>.</summary>
    public Fixture Fixture(string id) => fixtures[id].RequireHost();

    public TResult Result(string id)
    {
        _ = Fixture(id);
        return _results.Value[id].Value;
    }
}

public class DifferentialFixtureTests
{
    private static readonly IReadOnlyDictionary<string, Fixture> Fixtures = Fixture.Load("differential");

    private static readonly FixtureRun<DifferentialResult> Run =
        new(Fixtures, f => DifferentialResult.Run(f.SourcePath, f.Input));

    public static TheoryData<string> Ids => [.. Fixtures.Keys.Order(StringComparer.Ordinal)];

    [Theory]
    [MemberData(nameof(Ids))]
    public void Managed_and_native_builds_agree(string id)
    {
        var fixture = Run.Fixture(id);
        Assert.Equal(("accept", "accept"), (fixture.CsharpExpected, fixture.SafeSharpExpected));

        string expected = DifferentialResult.Describe(fixture.ExpectedExitCode, fixture.ExpectedOutput);
        Assert.Equal(new DifferentialResult(expected, expected, expected), Run.Result(id));
    }
}

/// <summary>Programs that .NET ends with an exception. The native program must end with the matching failure of ADR-0007.</summary>
public class FailingFixtureTests
{
    private static readonly IReadOnlyDictionary<string, Fixture> Fixtures = Fixture.Load("failing");

    private static readonly FixtureRun<(ProcessResult Managed, ProcessResult[] Native)> Run = new(Fixtures, Execute);

    public static TheoryData<string> Ids => [.. Fixtures.Keys.Order(StringComparer.Ordinal)];

    [Theory]
    [MemberData(nameof(Ids))]
    public void Fails_for_the_same_reason_on_both_targets(string id)
    {
        var fixture = Run.Fixture(id);
        var (managed, native) = Run.Result(id);

        Assert.Equal((fixture.ExpectedOutput, fixture.ManagedException), (managed.StandardOutput, managed.StandardError));
        // Each names a line of the program, see ADR-0046, except when the joining of strings needs too much memory. LocationTests checks which line.
        bool hasPlace = fixture.Id != "string_sum_of_lengths";
        Assert.All(native, run => Assert.Equal(hasPlace, run.StandardError != FailurePlace.Remove(run.StandardError)));
        Assert.All(native, run => Assert.Equal(
            (LlvmEmitter.FailureStatus, fixture.ExpectedOutput, $"safesharp: {fixture.NativeFailure}{HostTarget.LineEnd}"),
            (run.ExitCode, run.StandardOutput, FailurePlace.Remove(run.StandardError))));
    }

    private static (ProcessResult, ProcessResult[]) Execute(Fixture fixture)
    {
        using var directory = new TempDirectory();
        string assembly = directory.PathOf("managed.dll");
        var compilation = ManagedOracle.Compile(fixture.SourcePath, assembly);
        Assert.True(compilation.Succeeded, compilation.AllOutput);
        return (ManagedOracle.ExecuteInHost(assembly, fixture.Input), [Native(0), Native(3)]);

        ProcessResult Native(int optimization)
        {
            string executable = directory.PathOf($"native{optimization}.exe");
            var build = SafeSharpCli.RunInProcess("build", fixture.SourcePath, "-o", executable, "--opt", $"{optimization}");
            Assert.True(build.Succeeded, build.AllOutput);
            return NativeProgram.Execute(executable, fixture.Input);
        }
    }
}

/// <summary>The rules that make the metadata of the fixtures mean the same on every host.</summary>
public class FixtureRuleTests
{
    /// <summary>
    /// The loader reads "\r\n" in an expected output as the host's line end (ADR-0015). That is right only if every "\r\n"
    /// comes from WriteLine, so no fixture may write a carriage return itself: no constant text or character of a fixture
    /// that runs contains one, nor the text of an interpolated string, and no expected output has one outside of "\r\n".
    /// A character computed at run time, such as (char)x, is beyond this check. A "\r\n" that a program writes itself
    /// would be expected as "\n" on Linux; the comparison with .NET would then fail, so a gap here fails closed.
    /// </summary>
    [Fact]
    public void No_fixture_writes_a_carriage_return_itself()
    {
        var references = ManagedOracle.References.Select(r => MetadataReference.CreateFromFile(r)).ToArray();
        var fixtures = Fixture.Load("differential").Values.Concat(Fixture.Load("failing").Values).ToArray();
        var cancellation = TestContext.Current.CancellationToken;
        var found = new List<string>();
        foreach (var fixture in fixtures)
        {
            SyntaxTree[] trees = [.. ManagedOracle.Sources(fixture.SourcePath)
                .Select(f => CSharpSyntaxTree.ParseText(File.ReadAllText(f), path: f, cancellationToken: cancellation))];
            var compilation = CSharpCompilation.Create("fixture", trees, references);
            foreach (var tree in trees)
            {
                var model = compilation.GetSemanticModel(tree);
                found.AddRange(tree.GetRoot(cancellation).DescendantNodes()
                    .Where(node => model.GetConstantValue(node, cancellation) is { HasValue: true, Value: string text } && text.Contains('\r')
                        || model.GetConstantValue(node, cancellation) is { HasValue: true, Value: '\r' }
                        || node is InterpolatedStringTextSyntax part && part.TextToken.ValueText.Contains('\r'))
                    .Select(node => $"{fixture.Id}, line {node.GetLocation().GetLineSpan().StartLinePosition.Line + 1}: {node}"));
            }

            using var metadata = JsonDocument.Parse(File.ReadAllText(Path.ChangeExtension(fixture.SourcePath, ".json")));
            if (metadata.RootElement.TryGetProperty("expectedOutput", out var output)
                && output.GetString()!.Replace("\r\n", "", StringComparison.Ordinal).Contains('\r'))
            {
                found.Add($"{fixture.Id}: a carriage return in the expected output");
            }
        }

        Assert.InRange(fixtures.Length, 285, int.MaxValue); // All of them were read.
        Assert.Empty(found);
    }

    /// <summary>
    /// A line that <c>WriteLine</c> ends is expected as "\r\n", which the tests turn into the end of a line of Linux there. With
    /// "\n" alone a fixture passes on Linux and fails on Windows.
    /// </summary>
    [Fact]
    public void Every_line_is_expected_with_the_end_of_windows()
    {
        var found = new List<string>();
        foreach (var fixture in Fixture.Load("differential").Values.Concat(Fixture.Load("failing").Values))
        {
            using var metadata = JsonDocument.Parse(File.ReadAllText(Path.ChangeExtension(fixture.SourcePath, ".json")));
            bool writesLineFeeds = ManagedOracle.Sources(fixture.SourcePath).Select(File.ReadAllText)
                .Any(s => s.Contains("\\n", StringComparison.Ordinal) || s.Contains("\"\"\"", StringComparison.Ordinal));
            if (!writesLineFeeds && metadata.RootElement.TryGetProperty("expectedOutput", out var output)
                && output.GetString()!.Replace("\r\n", "", StringComparison.Ordinal).Contains('\n'))
            {
                found.Add(fixture.Id);
            }
        }

        Assert.Empty(found);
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
        if (Directory.Exists(fixture.SourcePath))
        {
            Assert.Equal(fixture.DiagnosticFile, Path.GetRelativePath(fixture.SourcePath, errors[0].File!).Replace('\\', '/'));
        }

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

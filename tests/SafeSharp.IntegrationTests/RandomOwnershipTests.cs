using System.Collections.Concurrent;
using SafeSharp.Backend.LLVM;

namespace SafeSharp.IntegrationTests;

/// <summary>
/// Property test: random programs that create, move, replace, borrow and drop owners and scalars, rendered in C# and in
/// Rust. SafeSharp and rustc must give the same verdict, and accepted
/// programs must behave like .NET and free every object exactly once on the checked heap. Programs
/// with arrays or with owners that can be null can also fail, and must then fail for the same reason on both targets.
/// </summary>
public class RandomOwnershipTests
{
    private static readonly Dictionary<string, string> Failures = new()
    {
        ["System.IndexOutOfRangeException"] = "index out of range",
        ["System.OverflowException"] = "negative array length",
        ["System.NullReferenceException"] = "null reference",
    };

    [Theory]
    [InlineData("objects")]
    [InlineData("arrays")]
    [InlineData("nested owners")]
    [InlineData("owners that can be null")]
    [InlineData("lent objects")]
    [InlineData("arrays of objects")]
    [InlineData("collections of objects")]
    public void Verdicts_match_rust_and_accepted_programs_are_memory_safe(string kind)
    {
        int firstSeed = RandomProgramTests.Setting("SAFESHARP_FUZZ_SEED", 1);
        int count = RandomProgramTests.Setting("SAFESHARP_FUZZ_COUNT", 60);
        var failures = new ConcurrentBag<string>();
        var verdicts = new ConcurrentBag<string>();

        Load.ForEach(
            Enumerable.Range(firstSeed, count),
            seed =>
            {
                var program = Generate(kind, seed);
                try
                {
                    verdicts.Add(Check(program, CanFail(kind)));
                }
                catch (Exception failure)
                {
                    failures.Add($"seed {seed}: {failure.Message}\n{program.CSharp}\n{program.Rust}");
                }
            });

        Assert.True(failures.IsEmpty, $"{failures.Count} failures\n" + string.Join("\n\n", failures.Take(3)));
        string Summary() => string.Join(", ", verdicts.CountBy(v => v).OrderBy(v => v.Key).Select(v => $"{v.Value} {v.Key}"));
        TestContext.Current.SendDiagnosticMessage($"{kind}, seeds {firstSeed} to {firstSeed + count - 1}: {Summary()}");
        if (count >= 40)
        {
            // Guards against a generator that only explores one side.
            string[] expected = kind is "lent objects" or "arrays of objects" or "collections of objects" ? ["accept", "moved", "borrowed", "reference"] : ["accept", "moved", "borrowed"];
            Assert.All(expected, v => Assert.True(verdicts.Count(x => x == v) > count / 10, $"too few programs with verdict '{v}': {Summary()}"));
        }
    }

    /// <summary>
    /// Programs that failed once, outside the default seeds, because of the generator (ADR-0015, step 9). M8 changed the
    /// generator's random draws, so these seeds now give other programs; the self-check below still guards that bug.
    /// </summary>
    [Theory]
    [InlineData("nested owners", 4_182)]
    [InlineData("nested owners", 4_680)]
    public void Programs_that_failed_once_pass(string kind, int seed)
    {
        Check(Generate(kind, seed), CanFail(kind));
    }

    /// <summary>The generator checks itself while it writes; this needs no compiler and covers more seeds.</summary>
    [Fact]
    public void The_nested_owner_generator_keeps_track_of_what_it_writes()
    {
        for (int seed = 1; seed <= 5_000; seed++)
        {
            _ = new NestedOwnerGenerator(seed).Generate();
        }
    }

    private static OwnershipProgram Generate(string kind, int seed) => kind switch
    {
        "nested owners" => new NestedOwnerGenerator(seed).Generate(),
        "owners that can be null" => new NullableOwnerGenerator(seed).Generate(),
        "lent objects" => new LentObjectGenerator(seed).Generate(),
        "arrays of objects" => new ObjectArrayGenerator(seed).Generate(),
        "collections of objects" => new CollectionOwnerGenerator(seed).Generate(),
        _ => new OwnershipProgramGenerator(seed, hasArrays: kind == "arrays").Generate(),
    };

    private static bool CanFail(string kind) => kind is "arrays" or "owners that can be null" or "lent objects" or "arrays of objects";

    /// <summary>Returns the verdict: "accept", "fails", "borrowed", "reference" or "moved".</summary>
    private static string Check(OwnershipProgram program, bool canFail)
    {
        using var directory = new TempDirectory();
        string source = directory.Write("Program.cs", program.CSharp);
        var check = SafeSharpCli.RunInProcess("check", source, "--diagnostics-format", "json");
        var diagnostics = JsonReport.Parse(check.StandardOutput).Diagnostics.Where(d => d.Severity == "error").ToArray();
        string[] errors = [.. diagnostics.Select(d => d.Code).Distinct()];
        Assert.Subset(new HashSet<string> { "SS200", "SS201", "SS202", "SS204", "SS208", "SS209", "SS210" }, errors.ToHashSet());

        // Both programs have the same lines. rustc reports repeated uses of the same moved value only once, so its lines
        // can be fewer, but each function must get the same verdict.
        var rustErrors = RustOracle.Errors(directory.Write("program.rs", program.Rust));
        string verdicts = $"rustc reports [{string.Join(", ", rustErrors.Select(e => $"{e.Code} at {e.Line}"))}], "
            + $"SafeSharp [{string.Join(", ", diagnostics.Select(d => $"{d.Code} at {d.StartLine}"))}]";

        // SafeSharp only looks for moved and borrowed variables in a program that uses its references correctly.
        bool isEarly = errors.Any(e => e is "SS209" or "SS210");
        var expected = rustErrors.Where(e => !isEarly || e.Matches("SS209") || e.Matches("SS210"));

        // rustc can report two errors for one access, like one for an element and one for the length that its index needs.
        Assert.True(
            expected.GroupBy(e => e.Line).All(line => diagnostics.Any(d => d.StartLine == line.Key && line.Any(e => e.Matches(d.Code)))),
            verdicts);
        var rejectedByRust = Functions(rustErrors.Select(e => e.Line));
        Assert.True(Functions(diagnostics.Select(d => d.StartLine!.Value)).IsSubsetOf(rejectedByRust), verdicts);
        if (errors.Length > 0)
        {
            var compilation = ManagedOracle.Compile(source, directory.PathOf("managed.dll"));
            Assert.True(compilation.Succeeded, compilation.AllOutput);
            return errors.Any(e => e is "SS201" or "SS202" or "SS208") ? "borrowed"
                : errors.Any(e => e is "SS209" or "SS210") ? "reference"
                : "moved";
        }

        if (canFail)
        {
            string assembly = directory.PathOf("managed.dll");
            var compilation = ManagedOracle.Compile(source, assembly);
            Assert.True(compilation.Succeeded, compilation.AllOutput);
            // In a process of its own, because the program writes its result.
            var managed = ManagedOracle.ExecuteInHost(assembly);
            if (managed.StandardError is { Length: > 0 } exception)
            {
                // The program writes only at its end, so a failure comes before any output.
                Assert.Equal("", managed.StandardOutput);
                foreach (var level in new[] { OptimizationLevel.O0, OptimizationLevel.O3 })
                {
                    foreach (var run in new[] { CheckedHeap.Run(source, level).Process, CheckedHeap.Execute(CheckedHeap.EmitModule(source), level) })
                    {
                        Assert.Equal(
                            (LlvmEmitter.FailureStatus, "", $"safesharp: {Failures[exception]}{HostTarget.LineEnd}"),
                            (run.ExitCode, run.StandardOutput, FailurePlace.Remove(run.StandardError)));
                    }
                }

                return "fails";
            }
        }

        var result = DifferentialResult.Run(source);
        Assert.StartsWith("exit ", result.Managed);
        Assert.True(ExitStatus.IsPortable(result.Managed), $"Linux cannot report the status unambiguously: {result.Managed}");
        Assert.Equal(new DifferentialResult(result.Managed, result.Managed, result.Managed), result);
        foreach (var level in new[] { OptimizationLevel.O0, OptimizationLevel.O3 })
        {
            var run = CheckedHeap.Run(source, level);
            Assert.Equal(result.Managed, $"exit {run.Process.ExitCode}, output '{run.Process.StandardOutput}'");
            Assert.True(run.Allocated > 0 && run.Allocated == run.Freed, $"{level}: {run.Allocated} allocated, {run.Freed} freed");
        }

        return "accept";

        HashSet<int> Functions(IEnumerable<int> errorLines) => [.. errorLines.Select(line => program.FunctionStarts.Last(start => start <= line))];
    }
}

/// <param name="FunctionStarts">The first line of each function, the same in both languages.</param>
internal sealed record OwnershipProgram(string CSharp, string Rust, int[] FunctionStarts);

using System.Collections.Concurrent;
using SafeSharp.Backend.LLVM;

namespace SafeSharp.IntegrationTests;

/// <summary>
/// Property test: random programs that create, move, replace, borrow and drop owners and scalars, rendered in C# and in
/// Rust. SafeSharp and rustc must give the same verdict, except that SafeSharp also rejects overwriting a live owner
/// (SS207). Accepted programs must behave like .NET and free every object exactly once on the checked heap. Programs
/// with arrays can also fail, and must then fail for the same reason on both targets.
/// </summary>
public class RandomOwnershipTests
{
    private static readonly Dictionary<string, string> Failures = new()
    {
        ["System.IndexOutOfRangeException"] = "array index out of range",
        ["System.OverflowException"] = "negative array length",
    };

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Verdicts_match_rust_and_accepted_programs_are_memory_safe(bool hasArrays)
    {
        int firstSeed = RandomProgramTests.Setting("SAFESHARP_FUZZ_SEED", 1);
        int count = RandomProgramTests.Setting("SAFESHARP_FUZZ_COUNT", 60);
        var failures = new ConcurrentBag<string>();
        var verdicts = new ConcurrentBag<string>();

        Parallel.For(
            firstSeed,
            firstSeed + count,
            new ParallelOptions { MaxDegreeOfParallelism = Math.Max(1, Environment.ProcessorCount / 2) },
            seed =>
            {
                var program = new OwnershipProgramGenerator(seed, hasArrays).Generate();
                try
                {
                    verdicts.Add(Check(program, hasArrays));
                }
                catch (Exception failure)
                {
                    failures.Add($"seed {seed}: {failure.Message}\n{program.CSharp}");
                }
            });

        Assert.True(failures.IsEmpty, $"{failures.Count} failures\n" + string.Join("\n\n", failures.Take(3)));
        string Summary() => string.Join(", ", verdicts.CountBy(v => v).OrderBy(v => v.Key).Select(v => $"{v.Value} {v.Key}"));
        TestContext.Current.SendDiagnosticMessage($"{(hasArrays ? "arrays" : "objects")}, seeds {firstSeed} to {firstSeed + count - 1}: {Summary()}");
        if (count >= 40)
        {
            // Guards against a generator that only explores one side.
            Assert.All(["accept", "moved", "borrowed"], v => Assert.True(verdicts.Count(x => x == v) > count / 10, $"too few programs with verdict '{v}': {Summary()}"));
        }
    }

    /// <summary>Returns the verdict: "accept", "fails", "borrowed", "moved" or "overwritten".</summary>
    private static string Check(OwnershipProgram program, bool hasArrays)
    {
        using var directory = new TempDirectory();
        string source = directory.Write("Program.cs", program.CSharp);
        var check = SafeSharpCli.RunInProcess("check", source, "--diagnostics-format", "json");
        var diagnostics = JsonReport.Parse(check.StandardOutput).Diagnostics.Where(d => d.Severity == "error").ToArray();
        string[] errors = [.. diagnostics.Select(d => d.Code).Distinct()];
        Assert.Subset(new HashSet<string> { "SS200", "SS201", "SS202", "SS204", "SS207", "SS208" }, errors.ToHashSet());

        // Both programs have the same lines. rustc reports repeated uses of the same moved value only once, so its lines
        // can be fewer, but each function must get the same verdict.
        var rustErrors = RustOracle.Errors(directory.Write("program.rs", program.Rust));
        string verdicts = $"rustc reports [{string.Join(", ", rustErrors.Select(e => $"{e.Code} at {e.Line}"))}], "
            + $"SafeSharp [{string.Join(", ", diagnostics.Select(d => $"{d.Code} at {d.StartLine}"))}]";
        Assert.True(rustErrors.All(e => diagnostics.Any(d => d.StartLine == e.Line && e.Matches(d.Code))), verdicts);
        var rejectedByRust = Functions(rustErrors.Select(e => e.Line));
        Assert.True(Functions(diagnostics.Where(d => d.Code != "SS207").Select(d => d.StartLine!.Value)).IsSubsetOf(rejectedByRust), verdicts);
        if (errors.Length > 0)
        {
            var compilation = ManagedOracle.Compile(source, directory.PathOf("managed.dll"));
            Assert.True(compilation.Succeeded, compilation.AllOutput);
            return errors.Any(e => e is "SS201" or "SS202" or "SS208") ? "borrowed"
                : errors.Any(e => e != "SS207") ? "moved"
                : "overwritten";
        }

        if (hasArrays)
        {
            string assembly = directory.PathOf("managed.dll");
            var compilation = ManagedOracle.Compile(source, assembly);
            Assert.True(compilation.Succeeded, compilation.AllOutput);
            if (ManagedOracle.ExceptionOf(assembly) is { } exception)
            {
                foreach (var level in new[] { OptimizationLevel.O0, OptimizationLevel.O3 })
                {
                    foreach (var run in new[] { CheckedHeap.Run(source, level).Process, CheckedHeap.Execute(CheckedHeap.EmitModule(source), level) })
                    {
                        Assert.Equal(
                            (LlvmEmitter.FailureStatus, "", $"safesharp: {Failures[exception]}\r\n"),
                            (run.ExitCode, run.StandardOutput, run.StandardError));
                    }
                }

                return "fails";
            }
        }

        var result = DifferentialResult.Run(source);
        Assert.StartsWith("exit ", result.Managed);
        Assert.Equal(new DifferentialResult(result.Managed, result.Managed, result.Managed), result);
        foreach (var level in new[] { OptimizationLevel.O0, OptimizationLevel.O3 })
        {
            var run = CheckedHeap.Run(source, level);
            Assert.Equal(result.Managed, $"exit {run.Process.ExitCode}, output ''"); // The run prints only its counters.
            Assert.True(run.Allocated > 0 && run.Allocated == run.Freed, $"{level}: {run.Allocated} allocated, {run.Freed} freed");
        }

        return "accept";

        HashSet<int> Functions(IEnumerable<int> errorLines) => [.. errorLines.Select(line => program.FunctionStarts.Last(start => start <= line))];
    }
}

/// <param name="FunctionStarts">The first line of each function, the same in both languages.</param>
internal sealed record OwnershipProgram(string CSharp, string Rust, int[] FunctionStarts);

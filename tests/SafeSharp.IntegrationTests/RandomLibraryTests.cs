using System.Collections.Concurrent;
using SafeSharp.Backend.LLVM;

namespace SafeSharp.IntegrationTests;

/// <summary>
/// Random sequences of operations on collections have the same output and the same failure on .NET and in native programs,
/// which access no freed or foreign memory. The settings are those of <see cref="RandomProgramTests"/>.
/// </summary>
public class RandomLibraryTests
{
    internal static readonly IReadOnlyDictionary<string, string> Failures = new Dictionary<string, string>
    {
        [""] = "",
        ["System.ArgumentOutOfRangeException"] = $"safesharp: argument out of range{HostTarget.LineEnd}",
        ["System.ArgumentException"] = $"safesharp: invalid argument{HostTarget.LineEnd}",
        ["System.InvalidOperationException"] = $"safesharp: empty collection{HostTarget.LineEnd}",
        ["System.Collections.Generic.KeyNotFoundException"] = $"safesharp: key not found{HostTarget.LineEnd}",
    };

    [Fact]
    public void Collections_behave_like_those_of_dotnet()
    {
        int firstSeed = RandomProgramTests.Setting("SAFESHARP_FUZZ_SEED", 1);
        int count = RandomProgramTests.Setting("SAFESHARP_FUZZ_COUNT", 40);
        var failures = new ConcurrentBag<string>();
        var reasons = new ConcurrentBag<string>();

        Load.ForEach(
            Enumerable.Range(firstSeed, count),
            seed =>
            {
                string source = new LibraryProgramGenerator(seed).Generate();
                using var directory = new TempDirectory();
                string path = directory.Write("Program.cs", source);
                string assembly = directory.PathOf("managed.dll");
                var compilation = ManagedOracle.Compile(path, assembly);
                Assert.True(compilation.Succeeded, $"seed {seed}: {compilation.AllOutput}\n{source}");
                var managed = ManagedOracle.ExecuteInHost(assembly);
                reasons.Add(managed.StandardError);
                if (!Failures.TryGetValue(managed.StandardError, out string? message))
                {
                    failures.Add($"seed {seed}: {managed.AllOutput}\n{source}");
                    return;
                }

                int exitCode = message.Length == 0 ? managed.ExitCode : LlvmEmitter.FailureStatus;
                foreach (var level in new[] { OptimizationLevel.O0, OptimizationLevel.O3 })
                {
                    var checkedRun = CheckedHeap.Run(path, level);
                    foreach (var native in new[] { checkedRun.Process, CheckedHeap.Execute(CheckedHeap.EmitModule(path), level) })
                    {
                        if ((exitCode, managed.StandardOutput, message) != (native.ExitCode, native.StandardOutput, native.StandardError))
                        {
                            failures.Add($"seed {seed} at {level}: {native.ExitCode} '{native.StandardError}' instead of {exitCode} '{message}'\n"
                                + $"{Difference(managed.StandardOutput, native.StandardOutput)}\n{source}");
                        }
                    }

                    if (checkedRun.Allocated != checkedRun.Freed)
                    {
                        failures.Add($"seed {seed} at {level}: {checkedRun.Freed} of {checkedRun.Allocated} objects freed\n{source}");
                    }
                }
            });

        Assert.True(failures.IsEmpty, $"{failures.Count} failures\n" + string.Join("\n\n", failures.Take(3)));
        // The default seeds reach every outcome. Another window of 40 may miss a rare one; in 400, a missing one points to the generator.
        bool reachesAll = (firstSeed == 1 && count >= 40) || count >= 400;
        Assert.True(!reachesAll || reasons.Distinct().Count() == Failures.Count, $"only {string.Join(", ", reasons.Distinct())}");
        TestContext.Current.SendDiagnosticMessage($"collections, seeds {firstSeed} to {firstSeed + count - 1}: {string.Join(", ", reasons.CountBy(r => r).OrderBy(r => r.Key).Select(r => $"{r.Value} {(r.Key.Length == 0 ? "end" : r.Key)}"))}");
    }

    private static string Difference(string expected, string actual)
    {
        string[] left = expected.Split('\n');
        string[] right = actual.Split('\n');
        int line = left.Zip(right).TakeWhile(p => p.First == p.Second).Count();
        return $"line {line + 1}: expected '{left.ElementAtOrDefault(line)}' but was '{right.ElementAtOrDefault(line)}'";
    }
}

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
                        if ((exitCode, managed.StandardOutput, message) != (native.ExitCode, native.StandardOutput, FailurePlace.Remove(native.StandardError)))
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

    /// <summary>
    /// Collections of objects, arrays and other collections, see ADR-0021. After each operation, the program also has exactly
    /// the objects that it should have.
    /// </summary>
    [Fact]
    public void Collections_of_objects_behave_like_those_of_dotnet_and_free_what_they_lose()
    {
        int firstSeed = RandomProgramTests.Setting("SAFESHARP_FUZZ_SEED", 1);
        int count = RandomProgramTests.Setting("SAFESHARP_FUZZ_COUNT", 40);
        var failures = new ConcurrentBag<string>();
        var reasons = new ConcurrentBag<string>();
        var expectedFailures = new Dictionary<string, string>(Failures)
        {
            ["System.NullReferenceException"] = $"safesharp: null reference{HostTarget.LineEnd}",
            ["System.IndexOutOfRangeException"] = $"safesharp: index out of range{HostTarget.LineEnd}",
        };

        Load.ForEach(
            Enumerable.Range(firstSeed, count),
            seed =>
            {
                var generator = new ObjectCollectionGenerator(seed);
                string source = generator.Generate();
                using var directory = new TempDirectory();
                string path = directory.Write("Program.cs", source);
                var check = SafeSharpCli.RunInProcess("check", path);
                if (!check.Succeeded)
                {
                    failures.Add($"seed {seed}: {check.AllOutput}\n{source}");
                    return;
                }

                string assembly = directory.PathOf("managed.dll");
                var compilation = ManagedOracle.Compile(path, assembly);
                Assert.True(compilation.Succeeded, $"seed {seed}: {compilation.AllOutput}\n{source}");
                var managed = ManagedOracle.ExecuteInHost(assembly);
                reasons.Add(managed.StandardError);
                if (!expectedFailures.TryGetValue(managed.StandardError, out string? message))
                {
                    failures.Add($"seed {seed}: {managed.AllOutput}\n{source}");
                    return;
                }

                int exitCode = message.Length == 0 ? managed.ExitCode : LlvmEmitter.FailureStatus;
                string output = CheckedHeap.WithoutMarkers(managed.StandardOutput);
                string module = CheckedHeap.EmitModule(path);
                foreach (var level in new[] { OptimizationLevel.O0, OptimizationLevel.O3 })
                {
                    var checkedRun = CheckedHeap.RunCounting(module, level);
                    var plainRun = CheckedHeap.Execute(module, level);
                    foreach (var native in new[] { checkedRun.Process, plainRun with { StandardOutput = CheckedHeap.WithoutMarkers(plainRun.StandardOutput) } })
                    {
                        if ((exitCode, output, message) != (native.ExitCode, native.StandardOutput, FailurePlace.Remove(native.StandardError)))
                        {
                            failures.Add($"seed {seed} at {level}: {native.ExitCode} '{native.StandardError}' instead of {exitCode} '{message}'\n"
                                + $"{Difference(output, native.StandardOutput)}\n{source}");
                        }
                    }

                    if (checkedRun.Allocated != checkedRun.Freed)
                    {
                        failures.Add($"seed {seed} at {level}: {checkedRun.Freed} of {checkedRun.Allocated} objects freed\n{source}");
                    }

                    if (!checkedRun.Live.SequenceEqual(generator.Live))
                    {
                        int marker = checkedRun.Live.Zip(generator.Live).TakeWhile(p => p.First == p.Second).Count();
                        failures.Add($"seed {seed} at {level}: {checkedRun.Live.ElementAtOrDefault(marker)} live objects instead of {generator.Live.ElementAtOrDefault(marker)} "
                            + $"at marker {marker + 1} of {generator.Live.Count}, line '{output.Split('\n').ElementAtOrDefault(marker)}'\n{source}");
                    }
                }
            });

        Assert.True(failures.IsEmpty, $"{failures.Count} failures\n" + string.Join("\n\n", failures.Take(3)));
        bool reachesAll = (firstSeed == 1 && count >= 40) || count >= 400;
        Assert.True(!reachesAll || reasons.Distinct().Count() == expectedFailures.Count, $"only {string.Join(", ", reasons.Distinct())}");
        TestContext.Current.SendDiagnosticMessage($"collections of objects, seeds {firstSeed} to {firstSeed + count - 1}: {string.Join(", ", reasons.CountBy(r => r).OrderBy(r => r.Key).Select(r => $"{r.Value} {(r.Key.Length == 0 ? "end" : r.Key)}"))}");
    }

    /// <summary>
    /// Strings that are created at run time, see ADR-0027: the same text everywhere, and no string is freed too early, twice or
    /// never.
    /// </summary>
    [Fact]
    public void Texts_are_those_of_dotnet_and_freed_exactly_once()
    {
        int firstSeed = RandomProgramTests.Setting("SAFESHARP_FUZZ_SEED", 1);
        int count = RandomProgramTests.Setting("SAFESHARP_FUZZ_COUNT", 40);
        var failures = new ConcurrentBag<string>();
        var reasons = new ConcurrentBag<string>();
        var expectedFailures = new Dictionary<string, string>
        {
            [""] = "",
            ["System.ArgumentOutOfRangeException"] = Failures["System.ArgumentOutOfRangeException"],
            ["System.NullReferenceException"] = $"safesharp: null reference{HostTarget.LineEnd}",
            ["System.IndexOutOfRangeException"] = $"safesharp: index out of range{HostTarget.LineEnd}",
        };

        Load.ForEach(
            Enumerable.Range(firstSeed, count),
            seed =>
            {
                string source = new TextProgramGenerator(seed).Generate();
                using var directory = new TempDirectory();
                string path = directory.Write("Program.cs", source);
                var check = SafeSharpCli.RunInProcess("check", path);
                if (!check.Succeeded)
                {
                    failures.Add($"seed {seed}: {check.AllOutput}\n{source}");
                    return;
                }

                string assembly = directory.PathOf("managed.dll");
                var compilation = ManagedOracle.Compile(path, assembly);
                Assert.True(compilation.Succeeded, $"seed {seed}: {compilation.AllOutput}\n{source}");
                var managed = ManagedOracle.ExecuteInHost(assembly);
                reasons.Add(managed.StandardError);
                if (!expectedFailures.TryGetValue(managed.StandardError, out string? message))
                {
                    failures.Add($"seed {seed}: {managed.AllOutput}\n{source}");
                    return;
                }

                int exitCode = message.Length == 0 ? managed.ExitCode : LlvmEmitter.FailureStatus;
                string module = CheckedHeap.EmitModule(path);
                foreach (var level in new[] { OptimizationLevel.O0, OptimizationLevel.O3 })
                {
                    var checkedRun = CheckedHeap.RunModule(module, level);
                    foreach (var native in new[] { checkedRun.Process, CheckedHeap.Execute(module, level) })
                    {
                        if ((exitCode, managed.StandardOutput, message) != (native.ExitCode, native.StandardOutput, FailurePlace.Remove(native.StandardError)))
                        {
                            failures.Add($"seed {seed} at {level}: {native.ExitCode} '{native.StandardError}' instead of {exitCode} '{message}'\n"
                                + $"{Difference(managed.StandardOutput, native.StandardOutput)}\n{source}");
                        }
                    }

                    if (checkedRun.Allocated != checkedRun.Freed || (message.Length == 0 && checkedRun.Allocated is null or 0))
                    {
                        failures.Add($"seed {seed} at {level}: {checkedRun.Freed} of {checkedRun.Allocated} strings and objects freed\n{source}");
                    }
                }
            });

        Assert.True(failures.IsEmpty, $"{failures.Count} failures\n" + string.Join("\n\n", failures.Take(3)));
        bool reachesAll = (firstSeed == 1 && count >= 40) || count >= 400;
        Assert.True(!reachesAll || reasons.Distinct().Count() == expectedFailures.Count, $"only {string.Join(", ", reasons.Distinct())}");
        TestContext.Current.SendDiagnosticMessage($"texts, seeds {firstSeed} to {firstSeed + count - 1}: {string.Join(", ", reasons.CountBy(r => r).OrderBy(r => r.Key).Select(r => $"{r.Value} {(r.Key.Length == 0 ? "end" : r.Key)}"))}");
    }

    internal static string Difference(string expected, string actual)
    {
        string[] left = expected.Split('\n');
        string[] right = actual.Split('\n');
        int line = left.Zip(right).TakeWhile(p => p.First == p.Second).Count();
        return $"line {line + 1}: expected '{left.ElementAtOrDefault(line)}' but was '{right.ElementAtOrDefault(line)}'";
    }
}

using System.Collections.Concurrent;
using SafeSharp.Backend.LLVM;

namespace SafeSharp.IntegrationTests;

/// <summary>Iterators and loops over types of the program, see ADR-0053.</summary>
public class IteratorTests
{
    /// <summary>Set SAFESHARP_FUZZ_SEED and SAFESHARP_FUZZ_COUNT for other programs. Everything allocated must be freed.</summary>
    [Fact]
    public void Random_iterators_take_turns_with_their_loops_as_on_dotnet()
    {
        int firstSeed = RandomProgramTests.Setting("SAFESHARP_FUZZ_SEED", 1);
        int count = RandomProgramTests.Setting("SAFESHARP_FUZZ_COUNT", 40);
        var failures = new ConcurrentBag<string>();
        Load.ForEach(
            Enumerable.Range(firstSeed, count),
            seed =>
            {
                string source = new IteratorProgramGenerator(seed).Generate();
                using var directory = new TempDirectory();
                string path = directory.Write("Program.cs", source);
                string assembly = directory.PathOf("managed.dll");
                var compilation = ManagedOracle.Compile(path, assembly);
                var check = SafeSharpCli.RunInProcess("check", path);
                if (!compilation.Succeeded || !check.Succeeded)
                {
                    failures.Add($"seed {seed}: {compilation.AllOutput}\n{check.AllOutput}\n{source}");
                    return;
                }

                var managed = ManagedOracle.ExecuteInHost(assembly);
                string module = CheckedHeap.EmitModule(path);
                foreach (var level in new[] { OptimizationLevel.O0, OptimizationLevel.O3 })
                {
                    var native = CheckedHeap.RunModule(module, level);
                    if ((managed.ExitCode, managed.StandardOutput, managed.StandardError) != (native.Process.ExitCode, native.Process.StandardOutput, native.Process.StandardError)
                        || native.Allocated != native.Freed
                        || managed.StandardOutput.Length == 0)
                    {
                        failures.Add($"seed {seed} at {level}: {native.Process.AllOutput}\ninstead of {managed.AllOutput}\n{source}");
                    }
                }
            });

        Assert.True(failures.IsEmpty, $"{failures.Count} failures\n" + string.Join("\n\n", failures.Take(3)));
    }
}

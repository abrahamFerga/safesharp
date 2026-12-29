using System.Collections.Concurrent;
using SafeSharp.Backend.LLVM;

namespace SafeSharp.IntegrationTests;

/// <summary>Patterns, <c>switch</c> expressions and unions, see ADR-0039.</summary>
public class PatternTests
{
    /// <summary>The methods get the ends of every range of their patterns, and one value more on each side.</summary>
    [Fact]
    public void Random_patterns_match_what_they_match_on_dotnet() => CompareWithDotnet(seed => new PatternProgramGenerator(seed).Generate());

    /// <summary><c>?.</c>, <c>??</c>, <c>??=</c> and patterns, with members that can be null themselves.</summary>
    [Fact]
    public void Random_forms_for_null_give_what_they_give_on_dotnet() => CompareWithDotnet(seed => new NullableFormsGenerator(seed).Generate());

    private static void CompareWithDotnet(Func<int, string> generate)
    {
        int firstSeed = RandomProgramTests.Setting("SAFESHARP_FUZZ_SEED", 1);
        int count = RandomProgramTests.Setting("SAFESHARP_FUZZ_COUNT", 40);
        var failures = new ConcurrentBag<string>();
        Load.ForEach(
            Enumerable.Range(firstSeed, count),
            seed =>
            {
                string source = generate(seed);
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

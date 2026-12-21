using System.Collections.Concurrent;
using System.Globalization;

namespace SafeSharp.IntegrationTests;

/// <summary>
/// Property test: random well-typed, terminating programs behave identically under .NET, native O0 and native O3.
/// Set SAFESHARP_FUZZ_SEED and SAFESHARP_FUZZ_COUNT to explore other programs; failures report seed and source.
/// </summary>
public class RandomProgramTests
{
    [Fact]
    public void Random_programs_agree_on_every_target()
    {
        int firstSeed = Setting("SAFESHARP_FUZZ_SEED", 1);
        int count = Setting("SAFESHARP_FUZZ_COUNT", 100);
        var failures = new ConcurrentBag<string>();
        var managedResults = new ConcurrentBag<string>();

        Load.ForEach(
            Enumerable.Range(firstSeed, count),
            seed =>
            {
                string source = new ProgramGenerator(seed).Generate();
                using var directory = new TempDirectory();
                var result = DifferentialResult.Run(directory.Write("Program.cs", source));
                managedResults.Add(result.Managed);
                if (!result.Managed.StartsWith("exit ", StringComparison.Ordinal)
                    || !ExitStatus.FitsInEightBits(result.Managed)
                    || result.NativeO0 != result.Managed
                    || result.NativeO3 != result.Managed)
                {
                    failures.Add($"seed {seed}: {result}\n{source}");
                }
            });

        Assert.True(failures.IsEmpty, $"{failures.Count} failures\n" + string.Join("\n\n", failures.Take(3)));

        // Guards against a generator whose programs all compute the same trivial value.
        Assert.True(count < 10 || managedResults.Distinct().Count() > count / 2, "generated programs are not diverse");
    }

    internal static int Setting(string name, int defaultValue) =>
        Environment.GetEnvironmentVariable(name) is { Length: > 0 } value ? int.Parse(value, CultureInfo.InvariantCulture) : defaultValue;
}

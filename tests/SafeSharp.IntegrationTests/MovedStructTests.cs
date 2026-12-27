using System.Collections.Concurrent;
using SafeSharp.Backend.LLVM;

namespace SafeSharp.IntegrationTests;

/// <summary>Structs with objects, see ADR-0030, section 2.</summary>
public class MovedStructTests
{
    private static readonly int FirstSeed = RandomProgramTests.Setting("SAFESHARP_FUZZ_SEED", 1);
    private static readonly int Count = RandomProgramTests.Setting("SAFESHARP_FUZZ_COUNT", 40);

    /// <summary>Each struct, and everything in it, is freed exactly once, whatever moved it and wherever.</summary>
    [Fact]
    public void Random_structs_with_objects_behave_as_on_dotnet() => ForEachSeed((seed, directory) =>
    {
        string source = new MovedStructProgramGenerator(seed).Generate();
        string path = directory.Write("Program.cs", source);
        var check = SafeSharpCli.RunInProcess("check", path);
        if (!check.Succeeded)
        {
            return $"{check.AllOutput}\n{source}";
        }

        if (Managed(directory, source, out string? failure) is not { } managed)
        {
            return failure;
        }

        string module = CheckedHeap.EmitModule(path);
        foreach (var level in new[] { OptimizationLevel.O0, OptimizationLevel.O3 })
        {
            var native = CheckedHeap.RunModule(module, level);
            if ((managed.ExitCode, managed.StandardOutput, managed.StandardError) != (native.Process.ExitCode, native.Process.StandardOutput, native.Process.StandardError)
                || native.Allocated != native.Freed
                || native.Allocated == 0)
            {
                return $"{level}: {native.Process.AllOutput}\n{native.Allocated} allocated, {native.Freed} freed\ninstead of {managed.AllOutput}\n{source}";
            }
        }

        return null;
    });

    /// <summary>
    /// Checks the generator with .NET alone: if every move clears the place that it moves from, the programs do the same. So none
    /// uses a place that it has moved, which the compiler would have to reject.
    /// </summary>
    [Fact]
    public void Random_programs_use_nothing_that_they_moved() => ForEachSeed((seed, directory) =>
    {
        string source = new MovedStructProgramGenerator(seed).Generate();
        string clearing = new MovedStructProgramGenerator(seed, clearsMovedPlaces: true).Generate();
        if (Managed(directory, source, out string? failure) is not { } managed || Managed(directory, clearing, out failure) is not { } cleared)
        {
            return failure;
        }

        return source != clearing && (managed.ExitCode, managed.StandardOutput, managed.StandardError) == (0, cleared.StandardOutput, "")
            ? null
            : $"{managed.AllOutput}\nbut with cleared places {cleared.AllOutput}\n{clearing}";
    });

    private static ProcessResult? Managed(TempDirectory directory, string source, out string? failure)
    {
        string assembly = directory.PathOf("managed.dll");
        var compilation = ManagedOracle.Compile(directory.Write("Managed.cs", source), assembly);
        failure = compilation.Succeeded ? null : $"{compilation.AllOutput}\n{source}";
        var result = compilation.Succeeded ? ManagedOracle.ExecuteInHost(assembly) : null;
        if (result is { StandardOutput.Length: 0 })
        {
            failure = $"no output: {result.AllOutput}\n{source}";
            return null;
        }

        return result;
    }

    private static void ForEachSeed(Func<int, TempDirectory, string?> run)
    {
        var failures = new ConcurrentBag<string>();
        Load.ForEach(
            Enumerable.Range(FirstSeed, Count),
            seed =>
            {
                using var directory = new TempDirectory();
                if (run(seed, directory) is { } failure)
                {
                    failures.Add($"seed {seed}: {failure}");
                }
            });

        Assert.True(failures.IsEmpty, $"{failures.Count} failures\n" + string.Join("\n\n", failures.Take(3)));
    }
}

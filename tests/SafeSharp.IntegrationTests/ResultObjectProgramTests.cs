using System.Collections.Concurrent;
using SafeSharp.Backend.LLVM;

namespace SafeSharp.IntegrationTests;

/// <summary>Results and options with objects, see ADR-0030, section 9.</summary>
public class ResultObjectProgramTests
{
    private static readonly int FirstSeed = RandomProgramTests.Setting("SAFESHARP_FUZZ_SEED", 1);
    private static readonly int Count = RandomProgramTests.Setting("SAFESHARP_FUZZ_COUNT", 40);

    /// <summary>Each result, and everything in it, is freed exactly once, whatever lent it, moved it or took its content, and wherever.</summary>
    [Fact]
    public void Random_results_with_objects_behave_as_on_dotnet() => ForEachSeed((seed, directory) =>
    {
        string source = new ResultObjectProgramGenerator(seed).Generate();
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
    /// Checks the generator with .NET alone: if every move, also by a pattern or Unwrap(), clears the place that it moves from, the programs do the same. So none
    /// uses a place that it has moved, which the compiler would have to reject.
    /// </summary>
    [Fact]
    public void Random_programs_use_nothing_that_they_moved() => ForEachSeed((seed, directory) =>
    {
        string source = new ResultObjectProgramGenerator(seed).Generate();
        string clearing = new ResultObjectProgramGenerator(seed, clearsMovedPlaces: true).Generate();
        if (Managed(directory, source, out string? failure) is not { } managed || Managed(directory, clearing, out failure) is not { } cleared)
        {
            return failure;
        }

        return source != clearing && (managed.ExitCode, managed.StandardOutput, managed.StandardError) == (0, cleared.StandardOutput, "")
            ? null
            : $"{managed.AllOutput}\nbut with cleared places {cleared.AllOutput}\n{clearing}";
    });

    /// <summary>A list whose links are results. Neither moving nor freeing it may need stack in proportion to its length.</summary>
    [Fact]
    public void Long_lists_through_results_need_no_stack()
    {
        string program = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "fixtures", "differential", "m8", "result_object_long_list.cs"));
        string longer = program.Replace("Count = 500;", "Count = 1000000;", StringComparison.Ordinal);
        Assert.NotEqual(program, longer);
        using var directory = new TempDirectory();

        var result = DifferentialResult.Run(directory.Write("p.cs", longer));

        Assert.StartsWith("exit 0, output '999999", result.Managed, StringComparison.Ordinal);
        Assert.Equal(new DifferentialResult(result.Managed, result.Managed, result.Managed), result);
    }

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

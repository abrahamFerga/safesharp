using System.Collections.Concurrent;
using SafeSharp.Backend.LLVM;

namespace SafeSharp.IntegrationTests;

/// <summary>Unions with objects, see ADR-0030, section 8.</summary>
public class MovedUnionTests
{
    private static readonly int FirstSeed = RandomProgramTests.Setting("SAFESHARP_FUZZ_SEED", 1);
    private static readonly int Count = RandomProgramTests.Setting("SAFESHARP_FUZZ_COUNT", 40);

    private static readonly string[] OwnershipCodes = ["SS200", "SS201", "SS202", "SS204", "SS208", "SS209", "SS210"];

    /// <summary>Each union, and everything in it, is freed exactly once, whatever lent it, moved it or took a case out of it, and wherever.</summary>
    [Fact]
    public void Random_unions_with_objects_behave_as_on_dotnet() => ForEachSeed((seed, directory) =>
    {
        string source = new MovedUnionProgramGenerator(seed).Generate();
        string path = directory.Write("Program.cs", source);
        var check = SafeSharpCli.RunInProcess("check", path);
        if (!check.Succeeded)
        {
            return $"{check.AllOutput}\n{source}";
        }

        return Difference(directory, path, source);
    });

    /// <summary>
    /// Programs that use one union after a pattern as if its variable were a copy, as it is in C#. Whether that is right depends on what
    /// the compiler makes of the pattern. It must reject the program, or the native program must do what C# does: silently, a union could
    /// otherwise see changes of the variable, or have lost its case.
    /// </summary>
    [Fact]
    public void Random_programs_that_forget_what_a_pattern_does_are_rejected_or_behave_as_on_dotnet()
    {
        int rejected = 0, accepted = 0;
        ForEachSeed((seed, directory) =>
        {
            string source = new MovedUnionProgramGenerator(seed, forgetsPattern: true).Generate();
            string path = directory.Write("Program.cs", source);
            var check = SafeSharpCli.RunInProcess("check", path, "--diagnostics-format", "json");
            if (check.Succeeded)
            {
                Interlocked.Increment(ref accepted);
                return Difference(directory, path, source);
            }

            Interlocked.Increment(ref rejected);
            string[] codes = [.. JsonReport.Parse(check.StandardOutput).Diagnostics.Where(d => d.Severity == "error").Select(d => d.Code).Distinct()];
            return codes.Length > 0 && codes.All(OwnershipCodes.Contains) ? null : $"{string.Join(", ", codes)}\n{check.AllOutput}\n{source}";
        });

        Assert.True(rejected > 0 && accepted > 0, $"{rejected} rejected, {accepted} accepted");
    }

    /// <summary>
    /// Checks the generator with .NET alone: if every move, also by a pattern, clears the place that it moves from, the programs do the same. So none
    /// uses a place that it has moved, which the compiler would have to reject.
    /// </summary>
    [Fact]
    public void Random_programs_use_nothing_that_they_moved() => ForEachSeed((seed, directory) =>
    {
        string source = new MovedUnionProgramGenerator(seed).Generate();
        string clearing = new MovedUnionProgramGenerator(seed, clearsMovedPlaces: true).Generate();
        if (Managed(directory, source, out string? failure) is not { } managed || Managed(directory, clearing, out failure) is not { } cleared)
        {
            return failure;
        }

        return source != clearing && (managed.ExitCode, managed.StandardOutput, managed.StandardError) == (0, cleared.StandardOutput, "")
            ? null
            : $"{managed.AllOutput}\nbut with cleared places {cleared.AllOutput}\n{clearing}";
    });

    /// <summary>
    /// The classes contain themselves only through unions. Neither moving nor freeing a list may need stack in proportion to its length;
    /// there is room for about 60 bytes per node here.
    /// </summary>
    [Fact]
    public void Long_lists_through_unions_need_no_stack()
    {
        string program = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "fixtures", "differential", "m7", "moved_union_long_list.cs"));
        string longer = program.Replace("Count = 500;", "Count = 1000000;", StringComparison.Ordinal);
        Assert.NotEqual(program, longer);
        using var directory = new TempDirectory();

        var result = DifferentialResult.Run(directory.Write("p.cs", longer));

        Assert.StartsWith("exit 0, output '999999", result.Managed, StringComparison.Ordinal);
        Assert.Equal(new DifferentialResult(result.Managed, result.Managed, result.Managed), result);
    }

    /// <summary>What the native program does differently from .NET, on the checked heap. Null if nothing.</summary>
    private static string? Difference(TempDirectory directory, string path, string source)
    {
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

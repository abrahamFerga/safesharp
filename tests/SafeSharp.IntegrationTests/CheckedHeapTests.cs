using System.Text.RegularExpressions;
using SafeSharp.Backend.LLVM;

namespace SafeSharp.IntegrationTests;

/// <summary>Accepted programs free every object exactly once and never touch an object after its free.</summary>
public class CheckedHeapTests
{
    private static readonly IReadOnlyDictionary<string, Fixture> Fixtures =
        Fixture.Load("differential").Where(f => f.Value.Stage != "M1").ToDictionary();

    private static readonly FixtureRun<(CheckedRun O0, CheckedRun O3)> Run = new(
        Fixtures,
        f => (CheckedHeap.Run(f.SourcePath, OptimizationLevel.O0, f.Input), CheckedHeap.Run(f.SourcePath, OptimizationLevel.O3, f.Input)));

    public static TheoryData<string> Ids => [.. Fixtures.Keys.Order(StringComparer.Ordinal)];

    [Theory]
    [MemberData(nameof(Ids))]
    public void Every_object_is_freed_exactly_once(string id)
    {
        var (unoptimized, optimized) = Run.Result(id);

        Assert.All([unoptimized, optimized], run =>
        {
            Assert.Equal((Run.Fixture(id).ExpectedExitCode, Run.Fixture(id).ExpectedOutput), (run.Process.ExitCode, run.Process.StandardOutput));
            Assert.True(run.Allocated > 0 || Run.Fixture(id).Stage != "M2", "the fixture allocates nothing");
            Assert.Equal(run.Allocated, run.Freed);
        });
        Assert.Equal(unoptimized.Allocated, optimized.Allocated);
    }

    public static TheoryData<OptimizationLevel> Levels => [OptimizationLevel.O0, OptimizationLevel.O3];

    [Theory]
    [MemberData(nameof(Levels))]
    public void The_acceptance_example_frees_its_object(OptimizationLevel level)
    {
        var run = CheckedHeap.RunModule(BoxModule(), level);

        Assert.Equal((42, 1, 1), (run.Process.ExitCode, run.Allocated, run.Freed));
    }

    /// <summary>The strings of the arguments and of the environment belong to the program, also those that it takes out or replaces.</summary>
    [Theory]
    [MemberData(nameof(Levels))]
    public void Arguments_and_variables_are_freed(OptimizationLevel level)
    {
        using var directory = new TempDirectory();
        string source = directory.Write("p.cs", """
            using System;
            static class Program
            {
                static int Main(string[] args)
                {
                    string first = args[0];
                    args[1] = args[1] + "!";
                    string? variable = Environment.GetEnvironmentVariable("SAFESHARP_TEST");
                    Console.WriteLine(first + args[1] + args[2] + (variable ?? "none") + (Environment.GetEnvironmentVariable("SAFESHARP_NONE") == null));
                    ReadOnlySpan<string> rest = args.AsSpan(1);
                    foreach (string arg in rest)
                    {
                        Console.Write(arg.AsSpan(arg.Length / 2).ToString() + ";");
                    }

                    args.AsSpan().Sort();
                    ReadOnlySpan<char> part = variable ?? "none";
                    Console.Write(args[1] + part.Slice(3).ToString());
                    return args.Length;
                }
            }
            """);
        string executable = directory.PathOf("program.exe");
        CheckedHeap.Build(CheckedHeap.Instrument(CheckedHeap.EmitModule(source)), level, executable);

        var run = CheckedHeap.Judge(NativeProgram.RequireFinished(executable, NativeProgram.Run(
            executable, ["one", "zwei\u00e4", ""], NativeProgram.TimeLimit, configureEnvironment: e => e["SAFESHARP_TEST"] = "value")));

        Assert.Equal((3, "onezwei\u00e4!valueTrue|i\u00e4!;;oneue"), (run.Process.ExitCode, run.Process.StandardOutput.ReplaceLineEndings("|")));
        Assert.True(run.Allocated >= 4, $"{run.Allocated} objects");
        Assert.Equal(run.Allocated, run.Freed);
    }

    [Fact]
    public void The_checked_heap_refuses_programs_with_too_many_objects()
    {
        using var directory = new TempDirectory();
        string source = directory.Write("p.cs", """
            sealed class Box { public int Value; }
            static class Program
            {
                static int Main()
                {
                    int sum = 0;
                    for (int i = 0; i < 200001; i++) { var box = new Box { Value = i }; sum ^= box.Value; }
                    return sum & 1;
                }
            }
            """);

        var refused = Assert.ThrowsAny<Xunit.Sdk.XunitException>(() => CheckedHeap.Run(source, OptimizationLevel.O0));

        Assert.Contains("too much for the checked heap", refused.Message);
    }

    // The remaining tests inject memory errors into a correct module, to prove that the checked heap detects them.
    [Theory]
    [MemberData(nameof(Levels))]
    public void The_checked_heap_detects_a_leak(OptimizationLevel level)
    {
        var run = CheckedHeap.RunModule(ReplaceFree(_ => ""), level);

        Assert.Equal((42, 1, 0), (run.Process.ExitCode, run.Allocated, run.Freed));
    }

    [Theory]
    [MemberData(nameof(Levels))]
    public void The_checked_heap_detects_a_double_free(OptimizationLevel level) =>
        AssertCrashes(ReplaceFree(free => free + free), level);

    [Theory]
    [MemberData(nameof(Levels))]
    public void The_checked_heap_detects_a_use_after_free(OptimizationLevel level) =>
        AssertCrashes(
            ReplaceOnce(BoxModule(), @"(  %r\d+ = getelementptr %""Box"", ptr (%r\d+), i32 0, i32 0\n)(?=  store i32 41)", "$1  call void @free(ptr $2)\n"),
            level);

    [Theory]
    [MemberData(nameof(Levels))]
    public void The_checked_heap_detects_a_reference_to_a_freed_object(OptimizationLevel level)
    {
        using var directory = new TempDirectory();
        string source = directory.Write(
            "p.cs",
            "sealed class C { public int X; } static class Program { static int Main() { var c = new C(); ref int r = ref c.X; r = 41; return r - 32; } }");
        string module = CheckedHeap.EmitModule(source);

        Assert.Equal((9, 1L, 1L), CheckedHeap.RunModule(module, level) is var run ? (run.Process.ExitCode, run.Allocated, run.Freed) : default);

        // The only field is at the address of the object.
        AssertCrashes(ReplaceOnce(module, @"(?=  store i32 41, ptr (%r\d+)\n)", "  call void @free(ptr $1)\n"), level);
    }

    [Theory]
    [MemberData(nameof(Levels))]
    public void The_checked_heap_detects_an_access_past_the_end(OptimizationLevel level) =>
        AssertCrashes(ReplaceOnce(BoxModule(), @"i32 0, i32 0(?=\n  store i32 41)", "i32 1, i32 0"), level);

    [Theory]
    [InlineData(OptimizationLevel.O0, 1)]
    [InlineData(OptimizationLevel.O0, 2)]
    [InlineData(OptimizationLevel.O0, 3)]
    [InlineData(OptimizationLevel.O3, 1)]
    [InlineData(OptimizationLevel.O3, 2)]
    [InlineData(OptimizationLevel.O3, 3)]
    public void The_checked_heap_detects_a_single_byte_past_a_one_byte_object(OptimizationLevel level, int offset)
    {
        using var directory = new TempDirectory();
        string source = directory.Write("p.cs", "sealed class D { public bool F; } static class Program { static int Main() { var d = new D(); d.F = true; return 9; } }");
        string module = CheckedHeap.EmitModule(source);

        Assert.Equal((9, 1L, 1L), CheckedHeap.RunModule(module, level) is var run ? (run.Process.ExitCode, run.Allocated, run.Freed) : default);
        AssertCrashes(ReplaceOnce(module, @"ptr (%r\d+), i32 0, i32 0(?=\n  %r\d+ = zext i1 true to i8\n  store i8 )", $"ptr $1, i32 {offset}, i32 0"), level);
    }

    /// <summary>Without the check, the accesses just outside an array are the ones that the heap must detect.</summary>
    [Theory]
    [InlineData(OptimizationLevel.O0, 3)]
    [InlineData(OptimizationLevel.O3, 3)]
    [InlineData(OptimizationLevel.O0, 2000000)]
    [InlineData(OptimizationLevel.O3, 2000000)]
    public void The_checked_heap_detects_an_unchecked_index(OptimizationLevel level, int index)
    {
        using var directory = new TempDirectory();
        string source = directory.Write("p.cs", $"static class Program {{ static int Main() {{ var a = new int[3]; a[{index}] = 1; return 9; }} }}");
        string module = CheckedHeap.EmitModule(source);

        var run = CheckedHeap.RunModule(module, level);
        Assert.Equal((LlvmEmitter.FailureStatus, $"safesharp: p.cs:1: index out of range{HostTarget.LineEnd}"), (run.Process.ExitCode, run.Process.StandardError));
        AssertCrashes(ReplaceOnce(module, "%valid = icmp ult i32 %index, %length", "%valid = icmp eq i32 0, 0"), level);
    }

    [Theory]
    [MemberData(nameof(Levels))]
    public void Running_out_of_memory_ends_the_program(OptimizationLevel level)
    {
        string module = ReplaceOnce(
            BoxModule(),
            @"declare ptr @calloc\(i64, i64\)\n",
            "define internal ptr @calloc(i64 %count, i64 %size) {\n  ret ptr null\n}\n");

        var result = CheckedHeap.Execute(module, level);

        // An access violation would mean that the null pointer was used.
        Assert.Equal((LlvmEmitter.FailureStatus, "", $"safesharp: out of memory{HostTarget.LineEnd}"), (result.ExitCode, result.StandardOutput, result.StandardError));
    }

    private static void AssertCrashes(string module, OptimizationLevel level)
    {
        var run = CheckedHeap.RunModule(module, level);

        Assert.Equal(HostTarget.InvalidAccess, run.Process.ExitCode);
        Assert.Null(run.Allocated);
    }

    private static string BoxModule() =>
        CheckedHeap.EmitModule(Path.Combine(AppContext.BaseDirectory, "examples", "m2", "Box.cs"));

    private static string ReplaceFree(Func<string, string> replacement)
    {
        const string Free = @"  call void @free\(ptr %r\d+\)\n";
        string module = BoxModule();
        return ReplaceOnce(module, Free, replacement(Assert.Single(Regex.Matches(module, Free)).Value));
    }

    private static string ReplaceOnce(string text, string pattern, string replacement)
    {
        Assert.Single(Regex.Matches(text, pattern));
        return Regex.Replace(text, pattern, replacement);
    }
}

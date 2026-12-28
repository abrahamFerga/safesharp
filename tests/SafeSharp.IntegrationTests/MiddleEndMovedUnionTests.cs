using SafeSharp.Backend.LLVM;
using SafeSharp.IR;
using static SafeSharp.IntegrationTests.MiddleEndMovedStructTests;

namespace SafeSharp.IntegrationTests;

/// <summary>
/// The middle end written in SafeSharp gives the same results as the one of the compiler for unions with objects (ADR-0030, section 8).
/// The programs are the ones of <see cref="MovedUnionPrograms"/>, with every form of a pattern that the frontend writes.
/// </summary>
public sealed class MiddleEndMovedUnionTests(Port port) : IClassFixture<Port>
{
    private readonly MiddleEndMovedStructTests _both = new(port);

    private static readonly int Count = RandomProgramTests.Setting("SAFESHARP_FUZZ_COUNT", 400);

    [Fact]
    public void The_analyses_give_the_same_result()
    {
        var random = new Random(50);
        var programs = Enumerable.Range(0, Count).Select(i =>
        {
            var program = new MovedUnionPrograms(random, hasWrongTags: i % 2 == 0, hasWrongUses: i % 4 > 0).WithSource();
            return ($"program {i}", MirFile.Write(program), AnalysisOf(program));
        }).ToArray();

        var wrong = programs.Where(p => p.Item3.StartsWith("SS", StringComparison.Ordinal)).ToArray();
        string all = string.Concat(wrong.Select(p => p.Item3));
        Assert.InRange(wrong.Length, Count / 4, Count * 3 / 4);
        Assert.All(
            ["SS200", "SS201", "SS202", "SS204", "SS208", "SS210", "loan of 'v", ".F1'", ".F3'", ".F4'"],
            part => Assert.Contains(part, all, StringComparison.Ordinal));
        _both.Compare(Analyze, programs);
    }

    [Fact]
    public void The_verifiers_report_the_same_errors_about_damaged_programs()
    {
        var random = new Random(53);
        var lowered = new List<(string, MirProgram)>();
        var elaborated = new List<(string, MirProgram)>();
        while (lowered.Count + elaborated.Count < Count)
        {
            string name = $"program {lowered.Count + elaborated.Count}";
            bool isElaborated = random.Next(3) > 0;
            var program = new MovedUnionPrograms(random, hasWrongTags: random.Next(2) == 0).WithSource();
            if (Damage(MirFile.Write(isElaborated ? Elaborate(program)! : program), random) is { } damaged)
            {
                (isElaborated ? elaborated : lowered).Add((name, damaged));
            }
        }

        // Damage rarely gives this error, so draw until one program has it. If none has, the test fails below.
        bool Takes(MirProgram program) => MirVerifier.CheckLowered(program).Any(e => e.Contains("takes _", StringComparison.Ordinal));
        bool isFound = lowered.Exists(p => Takes(p.Item2));
        for (int i = 0; i < 20 * Count && !isFound; i++)
        {
            if (Damage(MirFile.Write(new MovedUnionPrograms(random, hasWrongTags: false).WithSource()), random) is { } damaged && Takes(damaged))
            {
                lowered.Add(($"extra program {i}", damaged));
                isFound = true;
            }
        }

        string all = _both.CompareErrors(VerifyLowered, lowered) + _both.CompareErrors(VerifyElaborated, elaborated);
        Assert.All(["takes _", "copies _", "which is not live", "returns without ending"], part => Assert.Contains(part, all, StringComparison.Ordinal));
    }

    [Fact]
    public void The_emitter_writes_the_same_module()
    {
        var random = new Random(52);
        var programs = new List<(string, string, string)>();
        for (int i = 0; i < Count / 2; i++)
        {
            var program = Elaborate(new MovedUnionPrograms(random, hasWrongTags: i % 2 == 0).WithSource())!;
            Assert.True(MirVerifier.TryVerify(program, out var verified, out var errors), $"program {i}: {string.Join('\n', errors)}\n{MirPrinter.Print(program)}");
            programs.Add(Module($"program {i}", verified!, (NativeTarget)(i % 2)));
        }

        string all = string.Concat(programs.Select(p => p.Item3));
        Assert.All(["\"drop U\"", "\"drop Good\"", "\"share Bad\"", "\"drop Pair\""], name => Assert.Contains(name, all, StringComparison.Ordinal));
        _both.Compare(Emit, programs);
    }
}

using System.Collections.Immutable;
using SafeSharp.Backend.LLVM;
using SafeSharp.IR;
using static SafeSharp.IntegrationTests.MiddleEndMovedStructTests;

namespace SafeSharp.IntegrationTests;

/// <summary>
/// The middle end written in SafeSharp gives the same results as the one of the compiler for objects behind interfaces (ADR-0051).
/// The programs are the fixtures <c>dyn_*</c>, damaged in more ways than <see cref="MiddleEndTests"/> has time for with each program.
/// </summary>
public sealed class MiddleEndInterfaceTests(Port port) : IClassFixture<Port>
{
    private readonly MiddleEndMovedStructTests _both = new(port);

    private static readonly int Count = RandomProgramTests.Setting("SAFESHARP_FUZZ_COUNT", 1500);

    private static readonly Lazy<(string Name, MirProgram Program)[]> Fixtures = new(() =>
        [.. LoweredPrograms.All.Value.Lowered.Where(p => p.Name.Contains("/dyn_", StringComparison.Ordinal) && p.Program.Methods.Length < 80)]);

    [Fact]
    public void Everything_is_the_same_about_damaged_programs()
    {
        Assert.True(Fixtures.Value.Length > 15, $"only {Fixtures.Value.Length} fixtures");
        var random = new Random(151);
        var lowered = new List<(string, MirProgram)>();
        var elaborated = new List<(string, MirProgram)>();
        while (lowered.Count + elaborated.Count < Count)
        {
            var (name, program) = Fixtures.Value[random.Next(Fixtures.Value.Length)];
            bool isElaborated = random.Next(3) > 0;
            if ((isElaborated ? Elaborate(program) : program) is { } original && Damage(MirFile.Write(original), random) is { } damaged)
            {
                (isElaborated ? elaborated : lowered).Add(($"{name} {lowered.Count + elaborated.Count}", damaged));
            }
        }

        string all = _both.CompareErrors(VerifyLowered, lowered) + _both.CompareErrors(VerifyElaborated, elaborated);
        Assert.All(
            ["cannot be behind interface", "cannot be of class", "looks for class", "an interface that has fields", " as "],
            part => Assert.Contains(part, all, StringComparison.Ordinal));

        // What the verifiers accept has another meaning now, and both must agree about that, too.
        var analyzed = lowered.Where(p => MirVerifier.CheckLowered(p.Item2).IsEmpty).Select(p => (p.Item1, MirFile.Write(p.Item2), AnalysisOf(p.Item2))).ToArray();
        Assert.NotEmpty(analyzed);
        _both.Compare(Analyze, analyzed);
    }

    /// <summary>
    /// Classes, structs and interfaces that own each other in every way. This compares which classes are a group, and what the
    /// functions that free them do.
    /// </summary>
    [Fact]
    public void The_emitter_frees_random_classes_in_the_same_way()
    {
        var random = new Random(152);
        var programs = new List<(string, string, string)>();
        for (int i = 0; programs.Count < Count; i++)
        {
            string[] kinds = [.. Enumerable.Range(0, random.Next(3, 9)).Select(_ => random.Next(4) switch { 0 => "struct", 1 => "interface", _ => "class" })];
            ImmutableArray<ClassId> behind = [.. kinds.Index().Where(k => k.Item == "class").Select(k => new ClassId(k.Index))];
            ImmutableArray<MirClass> classes =
            [
                .. kinds.Select((kind, id) => new MirClass(
                    new ClassId(id), $"C{id}",
                    kind == "interface" ? [] : [.. Enumerable.Range(0, random.Next(1, 4)).Select(f => new MirField($"F{f}", Field()))],
                    IsStruct: kind == "struct",
                    Implementers: kind == "interface" ? [.. behind.Where(_ => random.Next(3) > 0)] : null)),
            ];
            var main = new MirMethod(
                new MethodId(0), "Program.Main()", MirType.Void, 0, [new MirLocal(LocalId.Return, MirType.Void, MirLocalKind.Return, null)], [new MirBlock([], new MirTerminator.Return())]);
            if (MirVerifier.TryVerify(new MirProgram(classes, [main], new MethodId(0)), out var verified, out _))
            {
                programs.Add(Module($"classes {i}", verified!, (NativeTarget)(i % 2)));
            }

            MirType Field()
            {
                int id = random.Next(kinds.Length);
                if (kinds[id] == "struct")
                {
                    return MirType.Struct(new ClassId(id));
                }

                var type = MirType.Nullable(MirType.Owner(new ClassId(id)));
                return random.Next(8) switch
                {
                    0 => MirType.Nullable(MirType.String),
                    1 => MirType.Int32,
                    2 => MirType.Nullable(MirType.Array(type)),
                    3 => MirType.Nullable(MirType.Array(MirType.Nullable(MirType.Array(type)))),
                    _ => type,
                };
            }
        }

        string all = string.Concat(programs.Select(p => p.Item3));
        Assert.Matches("define internal void @\"pass on C\\d\"[^}]*switch i32", all); // An interface leads back.
        _both.Compare(Emit, programs);
    }
}

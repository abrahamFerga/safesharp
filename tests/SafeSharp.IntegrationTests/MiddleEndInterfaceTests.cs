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
            ["looks for class", " as "],
            part => Assert.Contains(part, all, StringComparison.Ordinal));

        string rare = _both.CompareErrors(VerifyLowered, [.. Fixtures.Value.SelectMany(p => WrongClasses(p.Program).Select((program, i) => ($"{p.Name} {i}", program)))]);
        Assert.All(["cannot be of class", "cannot be behind interface", "an interface that has fields"], part => Assert.Contains(part, rare, StringComparison.Ordinal));

        // What the verifiers accept has another meaning now, and both must agree about that, too.
        var accepted = lowered.Where(p => MirVerifier.CheckLowered(p.Item2).IsEmpty).Select(p => (Name: p.Item1, Program: WithSource(p.Item2))).ToArray();
        var analyzed = new List<(string, string, string)>();
        foreach (var (name, program) in accepted)
        {
            try
            {
                analyzed.Add((name, MirFile.Write(program), AnalysisOf(program)));
            }
            catch (InvalidOperationException e) when (e.Message.Contains("without a source location", StringComparison.Ordinal))
            {
                // For example a return value that never gets a value: no source has this error, so the analysis stops instead of reporting it.
            }
        }

        Assert.True(analyzed.Count > accepted.Length * 9 / 10, $"only {analyzed.Count} of {accepted.Length} programs");
        _both.Compare(Analyze, analyzed);
    }

    /// <summary>
    /// Damage makes errors where the compiler never has one, for example in the calls that it generates. Such code has no place
    /// in the source, and the analyses refuse an error without a place, or about a temporary that has no value.
    /// </summary>
    private static MirProgram WithSource(MirProgram program)
    {
        int line = 0;
        return program with
        {
            Methods = [.. program.Methods.Select(m => m with
            {
                Locals = [.. m.Locals.Select(l => l.Kind == MirLocalKind.Temporary ? l with { Kind = MirLocalKind.User, Name = $"v{l.Id.Index}" } : l)],
                Blocks = [.. m.Blocks.Select(b => new MirBlock(
                    [.. b.Statements.Select(s => s switch
                    {
                        MirStatement.Assign assign => assign with { Span = assign.Span ?? Next() },
                        MirStatement.Replace replace => replace with { Span = replace.Span ?? Next() },
                        MirStatement.Check check => check with { Span = check.Span ?? Next() },
                        MirStatement.Rebind rebind => rebind with { Span = rebind.Span ?? Next() },
                        MirStatement.Close close => close with { Span = close.Span ?? Next() },
                        _ => s,
                    })],
                    b.Terminator is MirTerminator.Call call ? call with { Span = call.Span ?? Next() } : b.Terminator))],
            })],
        };

        SourceSpan Next() => new("Damaged.cs", ++line, 1, line, 20);
    }

    /// <summary>What random damage seldom hits: the lists of the interfaces, and the class or interface that an object is taken out as or put behind.</summary>
    private static IEnumerable<MirProgram> WrongClasses(MirProgram program)
    {
        foreach (var type in program.Classes.Where(c => c.IsInterface))
        {
            var behind = type.Implementers!.Value;
            ImmutableArray<ClassId> others = [new(-1), type.Id, new(program.Classes.Length), .. program.Classes.Where(c => c.IsStruct).Select(c => c.Id).Take(1), .. behind.Take(1)];
            foreach (var other in others)
            {
                yield return program with { Classes = program.Classes.SetItem(type.Id.Index, type with { Implementers = behind.Add(other) }) };
            }

            yield return program with { Classes = program.Classes.SetItem(type.Id.Index, type with { Fields = [new MirField("F", MirType.Int32)] }) };
            yield return program with { Classes = program.Classes.SetItem(type.Id.Index, type with { Implementers = [] }) };
        }

        foreach (var method in program.Methods)
        {
            foreach (var (b, block) in method.Blocks.Index())
            {
                foreach (var (s, statement) in block.Statements.Index())
                {
                    if (statement is MirStatement.Assign { Value: MirRvalue.Downcast or MirRvalue.Upcast } assign)
                    {
                        for (int id = -1; id <= program.Classes.Length; id++)
                        {
                            MirRvalue value = assign.Value is MirRvalue.Upcast upcast
                                ? upcast with { Interface = new ClassId(id) }
                                : (MirRvalue.Downcast)assign.Value with { Class = new ClassId(id) };
                            var changed = block with { Statements = block.Statements.SetItem(s, assign with { Value = value }) };
                            yield return program with { Methods = program.Methods.SetItem(method.Id.Index, method with { Blocks = method.Blocks.SetItem(b, changed) }) };
                        }
                    }
                }
            }
        }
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

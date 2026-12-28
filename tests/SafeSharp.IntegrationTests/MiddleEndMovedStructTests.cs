using System.Collections.Immutable;
using System.Globalization;
using SafeSharp.Analysis;
using SafeSharp.Backend.LLVM;
using SafeSharp.IR;

namespace SafeSharp.IntegrationTests;

/// <summary>
/// The middle end written in SafeSharp gives the same results as the one of the compiler for structs with objects (ADR-0030), as
/// <see cref="MiddleEndTests"/> shows for all other programs. Most of these programs are ones that the frontend never writes.
/// </summary>
public sealed class MiddleEndMovedStructTests(MiddleEndMovedStructTests.Port port) : IClassFixture<MiddleEndMovedStructTests.Port>
{
    /// <summary>The commands of the port, by their numbers.</summary>
    internal const int VerifyLowered = 1;
    internal const int VerifyElaborated = 2;
    internal const int Analyze = 3;
    internal const int Emit = 4;

    private const int Batch = 40;

    /// <summary>The port, on .NET and natively.</summary>
    public sealed class Port : IDisposable
    {
        private readonly TempDirectory _directory = new();

        public Port()
        {
            string source = Path.Combine(AppContext.BaseDirectory, "examples", "self-hosting", "MiddleEnd");
            string assembly = _directory.PathOf("managed.dll");
            var compilation = ManagedOracle.Compile(source, assembly);
            Assert.True(compilation.Succeeded, compilation.AllOutput);
            Sides =
            [
                ("dotnet", input => ManagedOracle.ExecuteInHost(assembly, input)),
                .. new[] { 0, 3 }.Select(level =>
                {
                    string executable = SafeSharpCli.Build(source, _directory.PathOf(HostTarget.Executable($"native{level}")), level);
                    return ($"O{level}", (Func<string, ProcessResult>)(input => NativeProgram.Execute(executable, input)));
                }),
            ];
        }

        internal (string Name, Func<string, ProcessResult> Run)[] Sides { get; }

        public void Dispose() => _directory.Dispose();
    }

    /// <summary>Every field of some classes with every type, so that each rule about fields decides something.</summary>
    [Fact]
    public void The_verifiers_agree_about_the_fields_of_structs_locks_and_resources()
    {
        int next = MovedStructPrograms.Classes.Length;
        MirClass[] more =
        [
            new(new ClassId(next), "Lock", [new("Value", MirType.Int32)], IsLock: true),
            new(new ClassId(next + 1), "Handle", [new("Number", MirType.Int64), new("Extra", MirType.Int32)], IsResource: true),
            new(new ClassId(next + 2), "T of Any", [], TypeParameter: "T"),
        ];
        ImmutableArray<MirClass> classes = [.. MovedStructPrograms.Classes, .. more];
        MirType[] simple = [MirType.Int32, MirType.Int64, MirType.String, MirType.Int32Array, .. classes.Select(c => c.IsStruct ? MirType.Struct(c.Id) : MirType.Owner(c.Id)), MirType.Owner(new ClassId(99))];
        MirType[] types =
        [
            .. simple, .. simple.Select(MirType.Nullable), .. simple.Select(MirType.Array), .. simple.Select(t => MirType.Nullable(MirType.Array(t))),
            .. simple.Select(t => MirType.Array(MirType.Nullable(t))), .. simple.Select(t => MirType.Reference(t, isExclusive: true)),
        ];
        var cases = new List<(string, MirProgram)>();
        foreach (var changed in classes)
        {
            for (int i = 0; i < changed.Fields.Length; i++)
            {
                foreach (var type in types)
                {
                    var other = classes.SetItem(changed.Id.Index, changed with { Fields = changed.Fields.SetItem(i, changed.Fields[i] with { Type = type }) });
                    cases.Add(($"{changed.Name}.{changed.Fields[i].Name} as {type}", Program(other)));
                }
            }
        }

        string all = CompareErrors(VerifyLowered, cases) + CompareErrors(VerifyElaborated, [.. cases.Select(c => (c.Item1, c.Item2 with { Classes = [.. c.Item2.Classes.Take(next + 2)] }))]);
        Assert.Contains("is a struct that moves", all, StringComparison.Ordinal);
        Assert.Contains("a lock with a struct that moves", all, StringComparison.Ordinal);
        Assert.Contains("struct contains itself", all, StringComparison.Ordinal);

        static MirProgram Program(ImmutableArray<MirClass> classes) => new(classes, [EntryPoint()], new MethodId(0));
    }

    private static MirMethod EntryPoint() => new(
        new MethodId(0), "Program.Main()", MirType.Void, 0, [new MirLocal(LocalId.Return, MirType.Void, MirLocalKind.Return, null)], [new MirBlock([], new MirTerminator.Return())]);

    [Fact]
    public void The_verifiers_agree_about_what_threads_get()
    {
        int next = MovedStructPrograms.Classes.Length;
        ImmutableArray<MirClass> classes =
        [
            .. MovedStructPrograms.Classes,
            new(new ClassId(next), "Plain", [new("X", MirType.Int32)], IsStruct: true),
            new(new ClassId(next + 1), "Lock", [new("Value", MirType.Int32)], IsLock: true),
        ];
        MirType[] types = [MirType.Int32, .. classes.Select(c => c.IsStruct ? MirType.Struct(c.Id) : MirType.Owner(c.Id))];
        var cases = new List<(string, MirProgram)>();
        foreach (var work in types)
        {
            foreach (var shared in types)
            {
                MirType[] own = [MirType.Int32, In(work), In(shared)];
                cases.Add(($"parallel work of {work} with {shared}", Program(new MirParallelCall(new MethodId(1)), own, [In(work), MirType.Int32, In(shared)])));
            }

            var change = MirType.Reference(work, isExclusive: true);
            var content = MirType.Reference(MirType.Int32, isExclusive: true);
            cases.Add(($"locked change of {work}", Program(new MirLockedCall(new MethodId(1)), [In(MirType.Owner(new ClassId(next + 1))), change], [change, content])));
        }

        cases.AddRange([.. cases.Take(3).Append(cases[^1]).Select(c => ($"{c.Item1}, not of the library", c.Item2 with { Methods = [.. c.Item2.Methods.Select(m => m with { IsOfLibrary = false })] }))]);
        string all = CompareErrors(VerifyLowered, cases);
        Assert.Contains("only a method of the library can have no code", all, StringComparison.Ordinal);
        Assert.Contains("its signature does not fit", all, StringComparison.Ordinal);
        Assert.Contains(cases, c => MirVerifier.CheckLowered(c.Item2).IsEmpty);

        static MirType In(MirType type) => MirType.Reference(type, isExclusive: false);

        MirProgram Program(MirTrustedBody body, MirType[] own, MirType[] target) => new(classes, [EntryPoint(), Method(1, target, null), Method(2, own, body)], new MethodId(0));

        static MirMethod Method(int id, MirType[] parameters, MirTrustedBody? body) => new(
            new MethodId(id), $"Program.M{id}()", MirType.Void, parameters.Length,
            [new MirLocal(LocalId.Return, MirType.Void, MirLocalKind.Return, null), .. parameters.Select((t, i) => new MirLocal(new LocalId(i + 1), t, MirLocalKind.Parameter, $"p{i}"))],
            [new MirBlock([], new MirTerminator.Fail(MirFailure.InvalidArgument))],
            body)
        {
            IsOfLibrary = body is not null,
        };
    }

    [Fact]
    public void The_verifiers_report_the_same_errors_about_damaged_programs()
    {
        var random = new Random(45);
        int count = RandomProgramTests.Setting("SAFESHARP_FUZZ_COUNT", 2000);
        var lowered = new List<(string, MirProgram)>();
        var elaborated = new List<(string, MirProgram)>();
        while (lowered.Count + elaborated.Count < count)
        {
            string name = $"program {lowered.Count + elaborated.Count}";
            bool isElaborated = random.Next(3) > 0;
            var program = MovedStructPrograms.Generate(random, isAccepted: isElaborated);
            if ((isElaborated ? Elaborate(program) : program) is { } original && Damage(MirFile.Write(original), random) is { } damaged)
            {
                (isElaborated ? elaborated : lowered).Add((name, damaged));
            }
        }

        string all = CompareErrors(VerifyLowered, lowered) + CompareErrors(VerifyElaborated, elaborated);
        Assert.All(["takes _", "copies _", "which is not live", "returns without ending"], part => Assert.Contains(part, all, StringComparison.Ordinal));
    }

    /// <summary>The same diagnostics, or the same program with releases.</summary>
    [Fact]
    public void The_analyses_give_the_same_result()
    {
        var random = new Random(46);
        var programs = Enumerable.Range(0, RandomProgramTests.Setting("SAFESHARP_FUZZ_COUNT", 1000)).Select(i =>
        {
            var program = MovedStructPrograms.Generate(random, isAccepted: i % 2 == 0);
            return ($"program {i}", MirFile.Write(program), AnalysisOf(program));
        }).ToArray();
        string all = string.Concat(programs.Where(p => p.Item3.StartsWith("SS", StringComparison.Ordinal)).Select(p => p.Item3));
        Assert.All(["SS200", "SS201", "SS202", "SS204", "SS208", "SS210", "a value with an object or array is moved", "the struct is incomplete"], code => Assert.Contains(code, all, StringComparison.Ordinal));
        Compare(Analyze, programs);
    }

    /// <summary>Also of programs that own chains and trees through structs, which the group of a recursive class frees.</summary>
    [Fact]
    public void The_emitter_writes_the_same_module()
    {
        var random = new Random(47);
        var programs = new List<(string, string, string)>();
        for (int i = 0; i < RandomProgramTests.Setting("SAFESHARP_FUZZ_COUNT", 400); i++)
        {
            var program = Elaborate(MovedStructPrograms.Generate(random, isAccepted: true))!;
            Assert.True(MirVerifier.TryVerify(program, out var verified, out var errors), $"program {i}: {string.Join('\n', errors)}\n{MirPrinter.Print(program)}");
            programs.Add(Module($"program {i}", verified!, (NativeTarget)(i % 2)));
        }

        string all = string.Concat(programs.Select(p => p.Item3));
        Assert.All(["\"drop Slot\"", "\"drop Both\"", "\"share Label\"", "\"drop Tree\""], name => Assert.Contains(name, all, StringComparison.Ordinal));
        Compare(Emit, programs);
    }

    /// <summary>
    /// Classes that own each other in every way: in fields, in arrays, and through structs in structs. This compares which of
    /// them are a group, and what its function passes on.
    /// </summary>
    [Fact]
    public void The_emitter_frees_random_classes_in_the_same_way()
    {
        var random = new Random(48);
        var programs = new List<(string, string, string)>();
        for (int i = 0; programs.Count < RandomProgramTests.Setting("SAFESHARP_FUZZ_COUNT", 1000); i++)
        {
            int count = random.Next(2, 9);
            bool[] isStruct = [.. Enumerable.Range(0, count).Select(_ => random.Next(2) == 0)];
            ImmutableArray<MirClass> classes = [.. Enumerable.Range(0, count).Select(id => new MirClass(
                new ClassId(id), $"C{id}", [.. Enumerable.Range(0, random.Next(1, 4)).Select(f => new MirField($"F{f}", Field()))], isStruct[id]))];
            if (MirVerifier.TryVerify(new MirProgram(classes, [EntryPoint()], new MethodId(0)), out var verified, out _))
            {
                programs.Add(Module($"classes {i}", verified!, (NativeTarget)(i % 2)));
            }

            MirType Field()
            {
                int id = random.Next(count);
                if (isStruct[id])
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
        Assert.Matches("define internal void @\"pass on C\\d\"[^}]*  call void @\"pass on C", all); // A struct in a struct leads back.
        Compare(Emit, programs);
    }

    /// <summary>What the port reads to emit a program, and the module of the compiler.</summary>
    internal static (string Name, string File, string Expected) Module(string name, VerifiedMirProgram program, NativeTarget target)
    {
        string header = $"{(target == NativeTarget.WindowsX64 ? 1 : 0)}\n{name.Length}\n{string.Concat(name.Select(c => $"{(int)c}\n"))}";
        return (name, header + MirFile.Write(program.Program), LlvmEmitter.Emit(program, name, target));
    }

    internal static MirProgram? Elaborate(MirProgram program)
    {
        var result = OwnershipAnalysis.Run(ReferenceLiveness.Run(program));
        return result.Diagnostics.IsEmpty ? result.Program : null;
    }

    internal static string AnalysisOf(MirProgram lowered)
    {
        var program = ReferenceLiveness.Run(lowered);
        var ownership = OwnershipAnalysis.Run(program);
        var diagnostics = ownership.Diagnostics.AddRange(BorrowAnalysis.Run(program));
        diagnostics = diagnostics.IsEmpty ? NullAnalysis.Run(program) : diagnostics;
        return diagnostics.IsEmpty
            ? MirFile.Write(ownership.Program!)
            : string.Concat(diagnostics.Select(d =>
                $"{d.Code} {d.Method!.Value.Index} {(d.Span is { } s ? $"{s.File}({s.StartLine},{s.StartColumn},{s.EndLine},{s.EndColumn})" : "")}: {d.Message}\n"));
    }

    /// <summary>Changes one or two numbers to ones that stand nearby, or that are close, until the file is one of a program.</summary>
    internal static MirProgram? Damage(string file, Random random)
    {
        string[] lines = file.Split('\n');
        for (int attempt = 0; attempt < 50; attempt++)
        {
            string[] damaged = [.. lines];
            for (int i = random.Next(2); i >= 0; i--)
            {
                int line = random.Next(random.Next(8) == 0 ? 1 : lines.Length / 4, lines.Length - 1);
                damaged[line] = random.Next(3) switch
                {
                    0 => lines[Math.Clamp(line + random.Next(-200, 200), 1, lines.Length - 2)],
                    1 => (long.Parse(lines[line], CultureInfo.InvariantCulture) + random.Next(-2, 3)).ToString(CultureInfo.InvariantCulture),
                    _ => random.Next(4).ToString(CultureInfo.InvariantCulture),
                };
            }

            if (MirFile.Read(string.Join('\n', damaged)) is { } program)
            {
                return program;
            }
        }

        return null;
    }

    /// <summary>Compares what both verifiers say, and returns all of it.</summary>
    internal string CompareErrors(int command, List<(string Name, MirProgram Program)> cases)
    {
        var programs = cases.ConvertAll(c =>
        {
            var errors = MirVerifier.CheckLowered(c.Program);
            if (command == VerifyElaborated)
            {
                MirVerifier.TryVerify(c.Program, out _, out errors);
            }

            return (c.Name, MirFile.Write(c.Program), string.Concat(errors.Select(e => $"{e}\n")));
        });
        Compare(command, programs);
        return string.Concat(programs.Select(p => p.Item3));
    }

    internal void Compare(int command, IReadOnlyCollection<(string Name, string File, string Expected)> programs) =>
        Load.ForEach(programs.Chunk(Batch).SelectMany(c => port.Sides.Select(s => (c, s))), work =>
        {
            var (batch, side) = work;
            string input = $"{batch.Length}\n{string.Concat(batch.Select(p => $"{command}\n{p.File}"))}";
            var result = side.Run(input);
            int position = 0;
            foreach (var (name, _, expected) in batch)
            {
                string text = $"{expected}end\n";
                string actual = result.StandardOutput[position..Math.Min(position + text.Length, result.StandardOutput.Length)];
                Assert.True(actual == text, $"{name}, {side.Name}: {Difference(text, actual)}\n{result.StandardError}");
                position += text.Length;
            }

            Assert.Equal((0, "", result.StandardOutput.Length), (result.ExitCode, result.StandardError, position));
        });

    private static string Difference(string expected, string actual)
    {
        int at = expected.Zip(actual).TakeWhile(p => p.First == p.Second).Count();
        int line = expected[..at].Count(c => c == '\n') + 1;
        return $"line {line}: expected '{expected.Split('\n').ElementAtOrDefault(line - 1)}' but was '{actual.Split('\n').ElementAtOrDefault(line - 1)}'";
    }
}

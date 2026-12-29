using System.Collections.Concurrent;
using System.Globalization;
using System.Text;
using SafeSharp.Analysis;
using SafeSharp.Backend.LLVM;
using SafeSharp.IR;

namespace SafeSharp.IntegrationTests;

/// <summary>
/// The middle end written in SafeSharp (ADR-0041), <c>examples/self-hosting/MiddleEnd</c>, gives the same results as the one of
/// the compiler, on .NET and natively at O0 and O3.
/// </summary>
public class MiddleEndTests
{
    /// <summary>How many programs one run gets, so that not every program needs a process.</summary>
    private const int Batch = 40;

    private static readonly string Source = Path.Combine(AppContext.BaseDirectory, "examples", "self-hosting", "MiddleEnd");

    private enum Command
    {
        Copy,
        VerifyLowered,
        VerifyElaborated,
        Analyze,
        Emit,
        Compile,
    }

    [Fact]
    public void Every_program_is_written_again_as_it_was()
    {
        var (lowered, _) = LoweredPrograms.All.Value;
        Assert.Contains(LoweredPrograms.NameOf(Source), lowered.Select(p => p.Name));
        Compare(Command.Copy, [.. lowered.Select(p =>
        {
            string file = MirFile.Write(p.Program);
            var read = MirFile.Read(file);
            Assert.NotNull(read);
            Assert.True(file == MirFile.Write(read), $"{p.Name} differs after reading it");
            Assert.True(MirPrinter.Print(p.Program) == MirPrinter.Print(read), $"{p.Name} has another meaning after reading it");
            return (p.Name, file, file);
        })]);
    }

    /// <summary>The compiler and the port agree about what is malformed. Neither ends in another way.</summary>
    [Fact]
    public void Damaged_files_are_malformed_for_both()
    {
        string[] lines = MirFile.Write(LoweredPrograms.All.Value.Lowered.First(p => p.Name.EndsWith("/m7/Route.cs", StringComparison.Ordinal)).Program).Split('\n');
        string[] replacements = ["", "x", "-", "-0", "01", "+1", " 1", "1 ", "0", "1", "2", "-1", "4", "99", "2147483647", "2147483648", "9223372036854775807", "-9223372036854775808", "9223372036854775808", "0\0", "1\0\0"];
        var random = new Random(41);
        var files = new List<string> { "", "safesharp-mir 2", "safesharp-mir 2\n", "safesharp-mir 1\n0\n0\n0\n0\n", "safesharp-mir 2\n0\n0\n0\n0\n", "safesharp-mir 2\n0\n0\n0\n", "safesharp-mir 2\n0\n0\n0\n0", "safesharp-mir 2\r\n0\n0\n0\n0\n", "safesharp-mir 2\n0\n0\n0\n0\n0\n", "safesharp-mir 2\n0\n0\n0\n0\0\n" };
        // At least some must stay right, so that writing them again is tested too. How many of these files do depends on the format.
        for (int i = 0, right = 0; i < 300 || right < 20; i++)
        {
            int line = random.Next(lines.Length - 1);
            var damaged = lines.ToList();
            switch (random.Next(4))
            {
                case 0:
                    damaged.RemoveAt(line);
                    break;
                case 1:
                    damaged.RemoveRange(line, damaged.Count - line);
                    break;
                case 2:
                    damaged.Insert(line, replacements[random.Next(replacements.Length)]);
                    break;
                default:
                    damaged[line] = replacements[random.Next(replacements.Length)];
                    break;
            }

            files.Add(string.Join('\n', damaged));
            right += MirFile.Read(files[^1]) is null ? 0 : 1;
        }

        int malformed = 0;
        using var directory = new TempDirectory();
        var programs = Build(directory);
        Load.ForEach(files, file =>
        {
            var read = MirFile.Read(file);
            Assert.True(read is null || MirFile.Write(read) == file);
            Interlocked.Add(ref malformed, read is null ? 1 : 0);
            string expected = read is null ? "malformed\n" : $"{file}end\n";
            Assert.All(programs, program =>
            {
                // Nothing is written before the whole input is known to be right.
                var result = program.Run($"1\n{(int)Command.Copy}\n{file}");
                Assert.Equal((read is null ? 2 : 0, ""), (result.ExitCode, result.StandardError));
                Assert.Equal(expected, result.StandardOutput);
            });
        });
        Assert.InRange(malformed, 150, files.Count - 20);
    }

    /// <summary>What the compiler itself verifies: every program as it is lowered, and as it goes to the backend.</summary>
    [Fact]
    public void The_verifiers_accept_what_the_compiler_accepts()
    {
        var (lowered, _) = LoweredPrograms.All.Value;
        Compare(Command.VerifyLowered, [.. lowered.Select(p => (p.Name, MirFile.Write(p.Program), ""))]);
        var elaborated = lowered.Select(p => (p.Name, Program: Elaborate(p.Program))).Where(p => p.Program is not null).ToArray();
        Assert.True(elaborated.Length > 300, $"only {elaborated.Length} programs");
        Compare(Command.VerifyElaborated, [.. elaborated.Select(p => (p.Name, MirFile.Write(p.Program!), Errors(p.Program!, isElaborated: true)))]);
    }

    /// <summary>
    /// The analyses report the same about every program that is lowered, also those that they reject, and elaborate the others
    /// in the same way.
    /// </summary>
    [Fact]
    public void The_analyses_give_the_same_result()
    {
        var programs = LoweredPrograms.All.Value.Lowered.Select(p => (p.Name, MirFile.Write(p.Program), Analyze(p.Program))).ToArray();
        int rejected = programs.Count(p => p.Item3.StartsWith("SS", StringComparison.Ordinal));
        Assert.True(rejected > 100, $"only {rejected} programs are rejected");
        Assert.True(programs.Length - rejected > 300, $"only {programs.Length - rejected} programs are accepted");
        Compare(Command.Analyze, programs);
    }

    /// <summary>Damaged programs whose structure is right, which mostly use, move and borrow other places than the original.</summary>
    [Fact]
    public void The_analyses_give_the_same_result_for_damaged_programs()
    {
        var programs = LoweredPrograms.All.Value.Lowered.Where(p => p.Program.Methods.Length < 60).ToArray();
        var random = new Random(43);
        int count = int.Parse(Environment.GetEnvironmentVariable("SAFESHARP_FUZZ_COUNT") ?? "2000", CultureInfo.InvariantCulture);
        var damaged = new List<(string Name, string File, string Expected)>();
        for (int seed = 0; damaged.Count < count; seed++)
        {
            var (name, program) = programs[random.Next(programs.Length)];
            if (Damage(MirFile.Write(program), random) is not { } other || !MirVerifier.CheckLowered(other).IsEmpty)
            {
                continue;
            }

            string file = MirFile.Write(other);
            string expected;
            try
            {
                expected = Analyze(other);
            }
            catch (InvalidOperationException)
            {
                continue; // A diagnostic would have no place in the source.
            }

            damaged.Add(($"{name}, seed {seed}", file, expected));
        }

        int rejected = damaged.Count(p => p.Expected.StartsWith("SS", StringComparison.Ordinal));
        TestContext.Current.SendDiagnosticMessage($"middle end: {rejected} of {count} damaged programs are rejected");
        Assert.True(rejected > count / 5, $"only {rejected} programs are rejected");
        Compare(Command.Analyze, damaged);
    }

    /// <summary>
    /// Programs in which some numbers of the file have other values, and still make a program. Many are wrong, and both
    /// verifiers say the same about each.
    /// </summary>
    [Fact]
    public void The_verifiers_report_the_same_errors_about_damaged_programs()
    {
        var programs = LoweredPrograms.All.Value.Lowered.Where(p => p.Program.Methods.Length < 60).ToArray();
        var random = new Random(42);
        int count = int.Parse(Environment.GetEnvironmentVariable("SAFESHARP_FUZZ_COUNT") ?? "4000", CultureInfo.InvariantCulture);
        var lowered = new List<(string, string, string)>();
        var elaborated = new List<(string, string, string)>();
        for (int seed = 0; lowered.Count + elaborated.Count < count; seed++)
        {
            var (name, program) = programs[random.Next(programs.Length)];
            bool isElaborated = random.Next(3) > 0;
            if ((isElaborated ? Elaborate(program) : program) is not { } original || Damage(MirFile.Write(original), random, alsoClasses: random.Next(4) == 0) is not { } damaged)
            {
                continue;
            }

            (isElaborated ? elaborated : lowered).Add(($"{name}, seed {seed}", MirFile.Write(damaged), Errors(damaged, isElaborated)));
        }

        int wrong = lowered.Concat(elaborated).Count(p => p.Item3.Length > 0);
        TestContext.Current.SendDiagnosticMessage($"middle end: {wrong} of {count} damaged programs are wrong");
        Assert.True(wrong > count / 5, $"only {wrong} programs are wrong");
        Compare(Command.VerifyLowered, lowered);
        Compare(Command.VerifyElaborated, elaborated);
    }

    /// <summary>
    /// A scoped parameter ends before the returned reference is bound, or a reference parameter is scoped although the method returns what
    /// it lends. The compiler never writes this.
    /// </summary>
    [Fact]
    public void The_verifiers_and_analyses_agree_about_scoped_parameters_that_end_early()
    {
        var lowered = new List<(string, string, string)>();
        var elaborated = new List<(string, string, string)>();
        foreach (var (name, program) in LoweredPrograms.All.Value.Lowered.Where((p, i) => i % 10 == 0 || p.Name.Contains("span", StringComparison.Ordinal) || p.Name.Contains("returned", StringComparison.Ordinal)))
        {
            foreach (var method in program.Methods.Where(m => m.ReturnType.IsReference && !m.IsOfLibrary))
            {
                foreach (var parameter in method.Locals.Skip(1).Take(method.ParameterCount).Where(p => p.Type.IsReference))
                {
                    string change = $"{name}, {method.Name}, {parameter.Id}";
                    if (Elaborate(program) is { } original)
                    {
                        var damaged = EndEarly(original, method.Id, parameter.Id);
                        elaborated.Add((change, MirFile.Write(damaged), Errors(damaged, isElaborated: true)));
                    }

                    try
                    {
                        var damaged = EndEarly(program, method.Id, parameter.Id);
                        if (MirVerifier.CheckLowered(damaged).IsEmpty)
                        {
                            lowered.Add((change, MirFile.Write(damaged), Analyze(damaged)));
                        }
                    }
                    catch (InvalidOperationException)
                    {
                        // A diagnostic would have no place in the source.
                    }
                }
            }
        }

        Assert.True(elaborated.Count(p => p.Item3.Contains("does not outlive the method", StringComparison.Ordinal)) > 20);
        Assert.True(lowered.Count(p => p.Item3.Contains("the parameter is scoped", StringComparison.Ordinal)) > 20);
        Compare(Command.VerifyElaborated, elaborated);
        Compare(Command.Analyze, lowered);
    }

    private static MirProgram EndEarly(MirProgram program, MethodId id, LocalId parameter)
    {
        var method = program.Methods[id.Index];
        return program with
        {
            Methods = program.Methods.SetItem(id.Index, method with
            {
                Locals = method.Locals.SetItem(parameter.Index, method.Locals[parameter.Index] with { IsScoped = true }),
                Blocks =
                [
                    .. method.Blocks.Select(b =>
                    {
                        int end = b.Statements.IndexOf(new MirStatement.StorageDead(parameter));
                        int bound = b.Statements.ToList().FindIndex(s => s is MirStatement.Assign { Destination.Root: var root } && root == LocalId.Return);
                        return end < 0 || bound < 0 || bound > end ? b : b with { Statements = b.Statements.RemoveAt(end).Insert(bound, b.Statements[end]) };
                    }),
                ],
            }),
        };
    }

    /// <summary>LLVM accepts no zero byte in a name. Half of a surrogate pair has no bytes of its own in UTF-8.</summary>
    [Fact]
    public void The_verifiers_agree_about_names_that_LLVM_cannot_have()
    {
        var program = LoweredPrograms.All.Value.Lowered.First(p => p.Program.Classes.Length > 0).Program;
        var damaged = new List<(string, string, string)>();
        foreach (string part in new[] { "\0", "\uD83D", "\uDE00", "\uDE00\uD83D", "\uD83D\uD83D\uDE00" })
        {
            Add(program with { Methods = program.Methods.SetItem(0, program.Methods[0] with { Name = $"{part}{program.Methods[0].Name}" }) }, "method name with a zero or half a character");
            Add(program with { Classes = program.Classes.SetItem(0, program.Classes[0] with { Name = $"{program.Classes[0].Name}{part}" }) }, "class name with a zero or half a character");
        }

        var pair = program with { Classes = program.Classes.SetItem(0, program.Classes[0] with { Name = "\uD83D\uDE00" }) };
        Assert.Equal("", Errors(pair, isElaborated: false));
        damaged.Add(("a pair", MirFile.Write(pair), ""));
        Compare(Command.VerifyLowered, damaged);

        void Add(MirProgram other, string error)
        {
            string errors = Errors(other, isElaborated: false);
            Assert.Contains(error, errors, StringComparison.Ordinal);
            damaged.Add((error, MirFile.Write(other), Encoding.UTF8.GetString(Encoding.UTF8.GetBytes(errors))));
        }
    }

    /// <summary>The mark "of the library" on the wrong methods: the entry point, a method that only the runtime has, and all or none.</summary>
    [Fact]
    public void The_verifiers_agree_about_the_mark_of_the_library()
    {
        var lowered = new List<(string, string, string)>();
        var elaborated = new List<(string, string, string)>();
        foreach (var (name, program) in LoweredPrograms.All.Value.Lowered.Where((p, i) => i % 20 == 0 || p.Program.Methods.Any(m => m.Trusted is not null)))
        {
            Add(name, "entry point", program, m => m.IsOfLibrary || m.Id == program.EntryPoint);
            Add(name, "all", program, _ => true);
            Add(name, "none", program, _ => false);
            Add(name, "no trusted one", program, m => m.IsOfLibrary && m.Trusted is null);
        }

        Assert.All(lowered.Concat(elaborated).Where(p => p.Item1.EndsWith(", entry point", StringComparison.Ordinal) || p.Item1.EndsWith(", all", StringComparison.Ordinal)), p =>
            Assert.Contains("entry point must not be a method of the library", p.Item3, StringComparison.Ordinal));
        Assert.Contains(lowered, p => p.Item3.Contains("only a method of the library can have no code", StringComparison.Ordinal));
        Compare(Command.VerifyLowered, lowered);
        Compare(Command.VerifyElaborated, elaborated);

        void Add(string name, string change, MirProgram program, Func<MirMethod, bool> isOfLibrary)
        {
            foreach (bool isElaborated in new[] { false, true })
            {
                if ((isElaborated ? Elaborate(program) : program) is { } original && Errors(original, isElaborated).Length == 0)
                {
                    var damaged = original with { Methods = [.. original.Methods.Select(m => m with { IsOfLibrary = isOfLibrary(m) })] };
                    (isElaborated ? elaborated : lowered).Add(($"{name}, {change}", MirFile.Write(damaged), Errors(damaged, isElaborated)));
                }
            }
        }
    }

    /// <summary>Changes one or two numbers to ones that stand nearby, or that are close, until the file is one of a program.</summary>
    private static MirProgram? Damage(string file, Random random, bool alsoClasses = false)
    {
        string[] lines = file.Split('\n');
        for (int attempt = 0; attempt < 50; attempt++)
        {
            string[] damaged = [.. lines];
            for (int i = random.Next(2); i >= 0; i--)
            {
                int line = random.Next(alsoClasses ? 1 : lines.Length / 4, lines.Length - 1); // Classes come first, and every error in them ends the check.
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

    /// <summary>What goes to the backend, without the parts that are only checked. Null if an analysis finds an error.</summary>
    private static MirProgram? Elaborate(MirProgram program)
    {
        var result = OwnershipAnalysis.Run(ReferenceLiveness.Run(program));
        return result.Diagnostics.IsEmpty ? result.Program : null;
    }

    /// <summary>The same LLVM IR for every program that goes to the backend, and for both targets.</summary>
    [Theory]
    [InlineData(NativeTarget.WindowsX64)]
    [InlineData(NativeTarget.LinuxX64)]
    public void The_emitter_writes_the_same_module(NativeTarget target)
    {
        var programs = new List<(string, string, string)>();
        foreach (var (name, lowered) in LoweredPrograms.All.Value.Lowered)
        {
            if (Elaborate(lowered) is { } program && MirVerifier.TryVerify(program, out var verified, out _))
            {
                string source = programs.Count % 10 == 0 ? "\"é\\\ud83d\ude00" : name;
                programs.Add((name, Header(source, target) + MirFile.Write(program), LlvmEmitter.Emit(verified!, source, target)));
            }
        }

        Assert.True(programs.Count > 300, $"only {programs.Count} programs");
        Compare(Command.Emit, programs);
    }

    /// <summary>What <see cref="Command.Emit"/> and <see cref="Command.Compile"/> read before the program.</summary>
    private static string Header(string source, NativeTarget target) =>
        $"{(target == NativeTarget.WindowsX64 ? 1 : 0)}\n{source.Length}\n{string.Concat(source.Select(c => $"{(int)c}\n"))}";

    /// <summary>Damaged programs that both verifiers accept have code that the frontend never writes.</summary>
    [Fact]
    public void The_emitter_writes_the_same_module_for_damaged_programs()
    {
        var programs = LoweredPrograms.All.Value.Lowered.Where(p => p.Program.Methods.Length < 60)
            .Select(p => (p.Name, Program: Elaborate(p.Program))).Where(p => p.Program is not null).ToArray();
        var random = new Random(44);
        int count = RandomProgramTests.Setting("SAFESHARP_FUZZ_COUNT", 1000);
        var damaged = new List<(string, string, string)>();
        for (int seed = 0; damaged.Count < count; seed++)
        {
            var (name, program) = programs[random.Next(programs.Length)];
            if (Damage(MirFile.Write(program!), random) is { } other && MirVerifier.TryVerify(other, out var verified, out _))
            {
                var target = (NativeTarget)(seed % 2);
                damaged.Add(($"{name}, seed {seed}", Header(name, target) + MirFile.Write(other), LlvmEmitter.Emit(verified!, name, target)));
            }
        }

        Compare(Command.Emit, damaged);
    }

    /// <summary>What the compiler does with a lowered program, and what <see cref="Command.Compile"/> writes for it.</summary>
    private static string Compile(MirProgram lowered, string source, NativeTarget target)
    {
        if (Errors(lowered, isElaborated: false) is { Length: > 0 } errors)
        {
            return errors;
        }

        string analyzed = Analyze(lowered);
        if (MirFile.Read(analyzed) is not { } program)
        {
            return analyzed;
        }

        return MirVerifier.TryVerify(program, out var verified, out _) ? LlvmEmitter.Emit(verified!, source, target) : Errors(program, isElaborated: true);
    }

    private static readonly (string Kind, Func<int, string> Generate)[] Generators =
    [
        ("statements", seed => new ProgramGenerator(seed).Generate()),
        ("collections", seed => new LibraryProgramGenerator(seed).Generate()),
        ("collections of objects", seed => new ObjectCollectionGenerator(seed).Generate()),
        ("texts", seed => new TextProgramGenerator(seed).Generate()),
        ("patterns", seed => new PatternProgramGenerator(seed).Generate()),
        ("owners", seed => new OwnershipProgramGenerator(seed, hasArrays: false).Generate().CSharp),
        ("owners and arrays", seed => new OwnershipProgramGenerator(seed, hasArrays: true).Generate().CSharp),
        ("nested owners", seed => new NestedOwnerGenerator(seed).Generate().CSharp),
        ("owners that can be null", seed => new NullableOwnerGenerator(seed).Generate().CSharp),
        ("lent objects", seed => new LentObjectGenerator(seed).Generate().CSharp),
        ("arrays of objects", seed => new ObjectArrayGenerator(seed).Generate().CSharp),
        ("collections that own", seed => new CollectionOwnerGenerator(seed).Generate().CSharp),
    ];

    /// <summary>The whole middle end, from the lowered program to the module or the diagnostics.</summary>
    [Fact]
    public void The_middle_end_gives_the_same_result_for_random_programs()
    {
        int first = RandomProgramTests.Setting("SAFESHARP_FUZZ_SEED", 1);
        int count = RandomProgramTests.Setting("SAFESHARP_FUZZ_COUNT", 300);
        int rejected = 0;
        var programs = new ConcurrentBag<(string Name, string File, string Expected)>();
        Load.ForEach(Enumerable.Range(first, count), seed =>
        {
            var (kind, generate) = Generators[seed % Generators.Length];
            string name = $"{kind}, seed {seed}";
            using var directory = new TempDirectory();
            string file = directory.Write("Program.cs", generate(seed));
            if (LoweredPrograms.Lower([file]) is not { } program)
            {
                // The frontend itself finds some loans that last too long.
                string output = SafeSharpCli.RunInProcess("check", file).AllOutput;
                Assert.True(output.Contains("SS2", StringComparison.Ordinal), $"{name}: {output}");
                Interlocked.Increment(ref rejected);
                return;
            }

            var target = (NativeTarget)(seed / Generators.Length % 2);
            programs.Add((name, Header(name, target) + MirFile.Write(program), Compile(program, name, target)));
        });
        Assert.True(rejected <= count / 5, $"{rejected} programs do not get to the middle end");
        Compare(Command.Compile, programs);
        int compiled = programs.Count(p => p.Expected.StartsWith("source_filename", StringComparison.Ordinal));
        TestContext.Current.SendDiagnosticMessage($"middle end: {compiled} of {count} random programs are accepted, {rejected} are rejected before");
        Assert.True(compiled > count / 3, $"only {compiled} programs are accepted");
    }

    /// <summary>
    /// The native port compiles itself. What comes out is what the compiler makes of it, and the program that LLVM makes of
    /// that text does the same again.
    /// </summary>
    [Fact]
    public void The_port_compiles_itself()
    {
        using var directory = new TempDirectory();
        var program = LoweredPrograms.Lower(ManagedOracle.Sources(Source))!;
        string expected = Compile(program, "MiddleEnd", HostTarget.Target);
        Assert.StartsWith("source_filename", expected, StringComparison.Ordinal);
        string input = $"1\n{(int)Command.Compile}\n{Header("MiddleEnd", HostTarget.Target)}{MirFile.Write(program)}";

        string executable = SafeSharpCli.Build(Source, directory.PathOf(HostTarget.Executable("first")), 3);
        for (int generation = 1; generation <= 2; generation++)
        {
            var result = NativeProgram.Execute(executable, input);
            Assert.Equal((0, ""), (result.ExitCode, result.StandardError));
            Assert.True(result.StandardOutput == $"{expected}end\n", $"generation {generation}: {Difference(expected, result.StandardOutput)}");
            executable = directory.PathOf(HostTarget.Executable($"next{generation}"));
            CheckedHeap.Build(result.StandardOutput[..^"end\n".Length], OptimizationLevel.O3, executable);
        }
    }

    /// <summary>The port frees every object once and touches none after that, also when it reports errors.</summary>
    [Fact]
    public void The_port_is_correct_on_the_checked_heap()
    {
        string module = CheckedHeap.EmitModule(Source);
        var programs = LoweredPrograms.All.Value.Lowered.Where(p => MirFile.Write(p.Program).Length < 12_000).ToArray();
        Assert.True(programs.Length > 50, $"only {programs.Length} programs are small");
        foreach (var level in new[] { OptimizationLevel.O0, OptimizationLevel.O3 })
        {
            using var directory = new TempDirectory();
            string executable = directory.PathOf(HostTarget.Executable("checked"));
            CheckedHeap.Build(CheckedHeap.Instrument(module), level, executable);
            Load.ForEach(programs.Index(), p =>
            {
                var target = (NativeTarget)(p.Index % 2);
                string input = $"1\n{(int)Command.Compile}\n{Header(p.Item.Name, target)}{MirFile.Write(p.Item.Program)}";
                var run = CheckedHeap.Judge(NativeProgram.Execute(executable, input));
                Assert.Equal((0, "", $"{Compile(p.Item.Program, p.Item.Name, target)}end\n"), (run.Process.ExitCode, run.Process.StandardError, run.Process.StandardOutput));
                Assert.True(run.Allocated > 100, $"{p.Item.Name}: {run.Allocated} objects");
                Assert.Equal(run.Allocated, run.Freed);
            });
        }
    }

    /// <summary>
    /// The port has the runtime as text, which nobody can check by reading. So it is a copy, made with
    /// <c>SAFESHARP_UPDATE_RUNTIME=1</c>, and this compares it.
    /// </summary>
    [Fact]
    public void The_table_of_the_runtime_is_up_to_date()
    {
        string expected = RuntimeTable();
        if (Environment.GetEnvironmentVariable("SAFESHARP_UPDATE_RUNTIME") == "1")
        {
            File.WriteAllText(Path.Combine(Path.GetDirectoryName(ThisFile())!, "..", "..", "examples", "self-hosting", "MiddleEnd", "RuntimeTable.cs"), expected);
        }

        Assert.Equal(expected, File.ReadAllText(Path.Combine(Source, "RuntimeTable.cs")).ReplaceLineEndings("\n"));
    }

    private static string ThisFile([System.Runtime.CompilerServices.CallerFilePath] string path = "") => path;

    private static string RuntimeTable()
    {
        // What a function is for: bit 0 for Windows and bit 1 for Linux without threads, bits 2 and 3 for the same with threads.
        var entries = new List<(string Name, string Needs, string Text, int Uses)>();
        for (int use = 0; use < 4; use++)
        {
            int at = 0;
            foreach (var (name, needs, text) in LlvmRuntime.Table(use % 2 == 0 ? NativeTarget.WindowsX64 : NativeTarget.LinuxX64, use >= 2))
            {
                // Each target keeps its own order, so a function that is elsewhere for another one gets a second entry.
                int known = entries.FindIndex(at, e => (e.Name, e.Needs, e.Text) == (name, string.Join(' ', needs), text));
                if (known >= 0)
                {
                    entries[known] = entries[known] with { Uses = entries[known].Uses | 1 << use };
                    at = known + 1;
                }
                else
                {
                    entries.Insert(at++, (name, string.Join(' ', needs), text, 1 << use));
                }
            }
        }

        var file = new StringBuilder("""
            namespace SafeSharp.MiddleEnd;

            // The runtime functions of native programs, copied from LlvmRuntime.cs of the compiler, which explains them. Do not change this
            // file: MiddleEndTests writes it if SAFESHARP_UPDATE_RUNTIME is 1.
            internal static class RuntimeTable
            {
                // Adds each function with the programs that it is for: 1 for Windows, 2 for Linux, and 4 and 8 for those with threads.
                public static void Fill(ref Runtime runtime)
                {

            """.ReplaceLineEndings("\n"));
        foreach (var (name, needs, text, uses) in entries)
        {
            string[] lines = text.Split('\n');
            string constant = string.Join("\n            + ", lines.Select((l, i) => Microsoft.CodeAnalysis.CSharp.SymbolDisplay.FormatLiteral(i < lines.Length - 1 ? l + "\n" : l, quote: true)));
            file.Append(CultureInfo.InvariantCulture, $"        runtime.Add({uses}, \"{name}\", \"{needs}\", {constant});\n");
        }

        return file.Append("    }\n}\n").ToString();
    }

    /// <summary>What the frontend does with a lowered program, up to the verifier.</summary>
    private static string Analyze(MirProgram lowered)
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

    private static string Errors(MirProgram program, bool isElaborated)
    {
        var errors = MirVerifier.CheckLowered(program);
        if (isElaborated)
        {
            MirVerifier.TryVerify(program, out _, out errors);
        }

        return string.Concat(errors.Select(e => $"{e}\n"));
    }

    private static void Compare(Command command, IReadOnlyCollection<(string Name, string File, string Expected)> programs)
    {
        using var directory = new TempDirectory();
        var sides = Build(directory);
        Load.ForEach(programs.Chunk(Batch).SelectMany(c => sides.Select(s => (c, s))), work =>
        {
            var (batch, side) = work;
            var input = new StringBuilder().Append(batch.Length).Append('\n');
            foreach (var (_, file, _) in batch)
            {
                input.Append((int)command).Append('\n').Append(file);
            }

            var result = side.Run(input.ToString());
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
    }

    private static string Difference(string expected, string actual)
    {
        int at = expected.Zip(actual).TakeWhile(p => p.First == p.Second).Count();
        int line = expected[..at].Count(c => c == '\n') + 1;
        return $"line {line}: expected '{expected.Split('\n').ElementAtOrDefault(line - 1)}' but was '{actual.Split('\n').ElementAtOrDefault(line - 1)}'";
    }

    private static (string Name, Func<string, ProcessResult> Run)[] Build(TempDirectory directory)
    {
        string assembly = directory.PathOf("managed.dll");
        var compilation = ManagedOracle.Compile(Source, assembly);
        Assert.True(compilation.Succeeded, compilation.AllOutput);
        return
        [
            ("dotnet", input => ManagedOracle.ExecuteInHost(assembly, input)), // The names in errors can have letters outside ASCII.
            .. new[] { 0, 3 }.Select(level =>
            {
                string executable = SafeSharpCli.Build(Source, directory.PathOf(HostTarget.Executable($"native{level}")), level);
                return ($"O{level}", (Func<string, ProcessResult>)(input => NativeProgram.Execute(executable, input)));
            }),
        ];
    }
}

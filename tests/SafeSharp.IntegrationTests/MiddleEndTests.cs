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
        string[] replacements = ["", "x", "-", "-0", "01", "+1", " 1", "1 ", "0", "1", "2", "-1", "4", "99", "2147483647", "2147483648", "9223372036854775807", "-9223372036854775808", "9223372036854775808"];
        var random = new Random(41);
        var files = new List<string> { "", "safesharp-mir 1", "safesharp-mir 1\n", "safesharp-mir 2\n0\n0\n0\n", "safesharp-mir 1\n0\n0\n0\n", "safesharp-mir 1\n0\n0\n0", "safesharp-mir 1\r\n0\n0\n0\n", "safesharp-mir 1\n0\n0\n0\n0\n" };
        for (int i = 0; i < 300; i++)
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
                var result = program.Run($"1\n{(int)Command.Copy}\n{file}");
                Assert.Equal((read is null ? 2 : 0, ""), (result.ExitCode, result.StandardError));
                Assert.EndsWith(expected, result.StandardOutput, StringComparison.Ordinal);
            });
        });
        Assert.InRange(malformed, 150, files.Count - 10);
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
            if ((isElaborated ? Elaborate(program) : program) is not { } original || Damage(MirFile.Write(original), random) is not { } damaged)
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

    /// <summary>Changes one or two numbers to ones that stand nearby, or that are close, until the file is one of a program.</summary>
    private static MirProgram? Damage(string file, Random random)
    {
        string[] lines = file.Split('\n');
        for (int attempt = 0; attempt < 50; attempt++)
        {
            string[] damaged = [.. lines];
            for (int i = random.Next(2); i >= 0; i--)
            {
                int line = random.Next(lines.Length / 4, lines.Length - 1); // Classes come first, and every error in them ends the check.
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
            ("dotnet", input => ManagedOracle.Execute(assembly, input)),
            .. new[] { 0, 3 }.Select(level =>
            {
                string executable = SafeSharpCli.Build(Source, directory.PathOf(HostTarget.Executable($"native{level}")), level);
                return ($"O{level}", (Func<string, ProcessResult>)(input => NativeProgram.Execute(executable, input)));
            }),
        ];
    }
}

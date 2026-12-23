using System.Collections.Concurrent;
using System.Collections.Immutable;
using System.Text;
using Microsoft.CodeAnalysis.Text;
using SafeSharp.Analysis;
using SafeSharp.Backend.LLVM;
using SafeSharp.Frontend.Roslyn;
using SafeSharp.IR;

namespace SafeSharp.IntegrationTests;

/// <summary>
/// The trial of ADR-0004: <c>examples/self-hosting/ReferenceLiveness.cs</c> is <see cref="ReferenceLiveness"/> written in
/// SafeSharp. On .NET and natively, it must end every reference where the original does.
/// </summary>
public class ReferenceLivenessPortTests
{
    private static readonly string Source = Path.Combine(AppContext.BaseDirectory, "examples", "self-hosting", "ReferenceLiveness.cs");

    /// <summary>Errors that are only found after references got their ends, so such a program also reaches the analysis.</summary>
    private static readonly string[] LaterErrors =
    [
        DiagnosticCodes.UseAfterMove, DiagnosticCodes.MoveWhileBorrowed, DiagnosticCodes.ConflictingBorrow, DiagnosticCodes.EscapingReference,
        DiagnosticCodes.MaybeMoved, DiagnosticCodes.AccessWhileBorrowed, DiagnosticCodes.MayBeNull,
    ];

    /// <summary>Every fixture and example that gets as far as the analysis, with the library that it uses, and the port itself.</summary>
    [Fact]
    public void Port_agrees_with_the_original_about_every_fixture_and_example()
    {
        string[] sources =
        [
            .. new[] { "fixtures", "examples" }
                .SelectMany(d => Directory.GetFiles(Path.Combine(AppContext.BaseDirectory, d), "*.cs", SearchOption.AllDirectories))
                .Order(StringComparer.Ordinal),
        ];
        var lowered = new ConcurrentDictionary<string, MirProgram>();
        Load.ForEach(sources, source =>
        {
            if (Lower(source) is { } program)
            {
                Assert.Empty(MirVerifier.CheckLowered(program));
                lowered[source] = program;
            }
        });

        Assert.Contains(Source, lowered.Keys);
        var methods = lowered.OrderBy(p => p.Key, StringComparer.Ordinal)
            .SelectMany(p => p.Value.Methods.Select(m => ($"{Path.GetRelativePath(AppContext.BaseDirectory, p.Key)}, {m.Name}", m)))
            .ToArray();
        var summary = Compare(methods);
        TestContext.Current.SendDiagnosticMessage($"liveness port: {lowered.Count} of {sources.Length} sources, {summary}");
        Assert.True(lowered.Count > 300, $"only {lowered.Count} of {sources.Length} sources reach the analysis");
        Assert.True(summary.Ends > 300 && summary.AddedBlocks > 10, summary.ToString());
    }

    /// <summary>
    /// Random control flow graphs, also ones that no C# source produces, such as loops through the entry block and
    /// branches with one target. The verifier would reject most of them, but the analysis only needs numbers in range.
    /// </summary>
    [Fact]
    public void Port_agrees_with_the_original_about_random_graphs()
    {
        var summary = Compare([.. Enumerable.Range(0, 20_000).Select(seed => ($"seed {seed}", RandomMethod(new Random(seed))))]);
        TestContext.Current.SendDiagnosticMessage($"liveness port, random graphs: {summary}");
        Assert.True(summary.Ends > 10_000 && summary.AddedBlocks > 1_000, summary.ToString());
    }

    /// <summary>The diagnostic heap crashes at an access after a free and at a second free, and counts what is missing.</summary>
    [Fact]
    public void Port_frees_every_object_once()
    {
        var input = new StringBuilder("50\n");
        for (int seed = 0; seed < 50; seed++)
        {
            WriteTables(input, RandomMethod(new Random(seed)));
        }

        Assert.All([OptimizationLevel.O0, OptimizationLevel.O3], level =>
        {
            var run = CheckedHeap.Run(Source, level, input.ToString());
            Assert.Equal((0, ""), (run.Process.ExitCode, run.Process.StandardError));
            Assert.True(run.Allocated > 1_000, $"only {run.Allocated} objects");
            Assert.Equal(run.Allocated, run.Freed);
        });
    }

    /// <summary>The tables are untrusted input (ADR-0004): nothing may be analyzed that is not in range.</summary>
    [Fact]
    public void Port_rejects_malformed_tables()
    {
        string[] inputs =
        [
            "", "x", "-1", "1", "1 0 0", "1 1 2 0 1 0 3", "1 1 1 4 1 0 3", "1 1 1 2 1 0 5", "1 1 1 2 1 0 0 1", "1 1 1 2 1 1 0 1 1 0 0 3",
            "1 1 1 2 1 1 0 0 1 1 0 3", "1 1 1 2 1 1 2 1 1 3", "1 1 1 2 1 0 3 0", "0 0", "99999999999999999999", "1 0 1 1 0 0 0 0 0 3", "1 1 1 2 1 0 3x",
        ];
        using var directory = new TempDirectory();
        var programs = Build(directory);
        Assert.All(inputs, input => Assert.All(programs, run =>
        {
            var result = run(input);
            Assert.Equal((2, ""), (result.ExitCode, result.StandardError));
            Assert.EndsWith($"malformed input{HostTarget.LineEnd}", result.StandardOutput, StringComparison.Ordinal);
        }));
    }

    private sealed record Summary(int Methods, int Ends, int AddedBlocks)
    {
        public override string ToString() => $"{Methods} methods, {Ends} ends of references, {AddedBlocks} added blocks";
    }

    /// <summary>Runs the port once per target, with the tables of all methods.</summary>
    private static Summary Compare((string Name, MirMethod Method)[] methods)
    {
        var input = new StringBuilder().Append(methods.Length).Append('\n');
        var expected = new List<(string Method, string Line)>();
        int ends = 0;
        int addedBlocks = 0;
        foreach (var (name, method) in methods)
        {
            WriteTables(input, method);
            string[] lines = [.. Describe(method, Analyze(method))];
            expected.AddRange(lines.Select(l => (name, l)));
            ends += lines.Sum(l => l.Count(c => c == '~'));
            addedBlocks += lines.Length - 1 - method.Blocks.Length;
        }

        using var directory = new TempDirectory();
        foreach (var run in Build(directory))
        {
            var result = run(input.ToString());
            Assert.Equal((0, ""), (result.ExitCode, result.StandardError));
            string[] actual = result.StandardOutput.Split(HostTarget.LineEnd);
            for (int i = 0; i < expected.Count; i++)
            {
                Assert.True(
                    expected[i].Line == actual.ElementAtOrDefault(i),
                    $"{expected[i].Method}: expected '{expected[i].Line}' but was '{actual.ElementAtOrDefault(i)}' in line {i + 1}");
            }

            Assert.Equal([""], actual[expected.Count..]);
        }

        return new Summary(methods.Length, ends, addedBlocks);
    }

    /// <summary>The port on .NET and as a native program at O0 and O3.</summary>
    private static Func<string, ProcessResult>[] Build(TempDirectory directory)
    {
        string assembly = directory.PathOf("managed.dll");
        var compilation = ManagedOracle.Compile(Source, assembly);
        Assert.True(compilation.Succeeded, compilation.AllOutput);
        return
        [
            input => ManagedOracle.Execute(assembly, input),
            .. new[] { 0, 3 }.Select(optimization =>
            {
                string executable = SafeSharpCli.Build(Source, directory.PathOf(HostTarget.Executable($"native{optimization}")), optimization);
                return (Func<string, ProcessResult>)(input => NativeProgram.Execute(executable, input));
            }),
        ];
    }

    private static MirMethod Analyze(MirMethod method) =>
        ReferenceLiveness.Run(new MirProgram([], [method], method.Id)).Methods[0];

    /// <summary>
    /// The steps of <see cref="RoslynFrontend"/> before the analysis, which has no result of its own. Null if an error ends
    /// the compilation before that. The numbers make the names unique, as the verifier requires.
    /// </summary>
    private static MirProgram? Lower(string path)
    {
        byte[] bytes = File.ReadAllBytes(path);
        var compiled = RoslynFrontend.Compile(path, bytes);
        if (compiled.Diagnostics.Any(d => d.Severity == DiagnosticSeverity.Error && !LaterErrors.Contains(d.Code)))
        {
            return null;
        }

        var sink = new DiagnosticSink(path);
        var tree = CSharpProgram.Parse(SourceText.From(bytes, bytes.Length), path);
        var compilation = CSharpProgram.Create(tree);
        if (SubsetValidation.Run(compilation, tree, sink) is not { } valid)
        {
            return null;
        }

        var symbols = new ProgramSymbols(compilation, valid.Types, valid.Bodies);
        var methods = new List<MirMethod>();
        LowerRemaining();
        symbols.AddUnusedGenericMethods();
        LowerRemaining();
        if (sink.HasErrors)
        {
            return null;
        }

        if (compiled.Program is { } verified)
        {
            // The compiler itself must have analyzed the same methods.
            Assert.Equal(verified.Program.Methods.Select(CountEnds), methods.Select(m => CountEnds(Analyze(m))));
        }

        return new MirProgram(
            [.. symbols.Classes.Select((c, i) => c with { Name = $"{c.Name}#{i}" })],
            [.. methods.Select((m, i) => m with { Name = $"{m.Name}#{i}" })],
            symbols.GetMethod(compilation.GetEntryPoint(TestContext.Current.CancellationToken)!));

        static int CountEnds(MirMethod method) => method.Blocks.Sum(b => b.Statements.Count(s => IsEndOfReference(method, s)));

        void LowerRemaining()
        {
            while (methods.Count < symbols.Methods.Count)
            {
                var (method, lendsExclusively) = symbols.Methods[methods.Count];
                methods.Add(MethodLowerer.Lower(method, symbols, sink, lendsExclusively));
            }
        }
    }

    /// <summary>The format is described in the port.</summary>
    private static void WriteTables(StringBuilder output, MirMethod method)
    {
        Write([method.Locals.Length, .. method.Locals.SelectMany(l => new[] { Number(l.Type.IsReference), (int)l.Kind }), method.Blocks.Length]);
        foreach (var block in method.Blocks)
        {
            Write([block.Statements.Length]);
            foreach (var statement in block.Statements)
            {
                Write(statement switch
                {
                    MirStatement.Assign assign =>
                    [
                        0, assign.Destination.Root.Index, Number(assign.Destination.IsLocal), Number(assign.Value is MirRvalue.Hold),
                        .. Counted(MirFacts.PlacesOf(assign.Value)),
                    ],
                    MirStatement.StorageDead dead => [1, dead.Local.Index],
                    _ => [2, .. Counted(MirFacts.PlacesOf(statement))],
                });
            }

            Write(block.Terminator switch
            {
                MirTerminator.Goto jump => [0, jump.Target.Index],
                MirTerminator.CondBranch branch => [1, branch.IfTrue.Index, branch.IfFalse.Index, .. Counted(MirFacts.PlacesOf(branch))],
                MirTerminator.Call call =>
                [
                    2, call.Next.Index,
                    .. call.Destination is { } destination ? new[] { 1, destination.Root.Index, Number(destination.IsLocal) } : [0],
                    .. Counted(call.Arguments.OfType<MirOperand.Copy>().Select(c => c.Place)),
                    .. Counted(call.Arguments.OfType<MirOperand.Move>().Select(m => new Place(m.Source))),
                ],
                MirTerminator.Return => [3],
                MirTerminator.Fail => [4],
                _ => throw new InvalidOperationException($"Unknown terminator {block.Terminator}."),
            });
        }

        void Write(IEnumerable<int> numbers) => output.AppendJoin(' ', numbers).Append('\n');

        static int Number(bool value) => value ? 1 : 0;

        static IEnumerable<int> Counted(IEnumerable<Place> places)
        {
            int[] roots = [.. places.Select(p => p.Root.Index)];
            return roots.Prepend(roots.Length);
        }
    }

    /// <summary>
    /// What the port must write. The analysis keeps every statement except the old ends of references, in its order, so
    /// the position gives the number of a statement, and the statement itself confirms it.
    /// </summary>
    private static IEnumerable<string> Describe(MirMethod before, MirMethod after)
    {
        yield return $"{after.Blocks.Length}";
        for (int i = 0; i < after.Blocks.Length; i++)
        {
            ImmutableArray<MirStatement> original = i < before.Blocks.Length ? before.Blocks[i].Statements : [];
            int next = 0;
            var line = new StringBuilder();
            foreach (var statement in after.Blocks[i].Statements)
            {
                if (IsEndOfReference(before, statement))
                {
                    line.Append($"~{((MirStatement.StorageDead)statement).Local.Index} ");
                    continue;
                }

                while (IsEndOfReference(before, original[next]))
                {
                    next++;
                }

                Assert.Same(original[next], statement);
                line.Append($"{next++} ");
            }

            Assert.All(original[next..], s => Assert.True(IsEndOfReference(before, s)));
            yield return line.Append('>').Append(string.Concat(after.Blocks[i].Terminator.Successors.Select(s => $" {s.Index}"))).ToString();
        }
    }

    /// <summary>Whether a statement ends a reference of the kind that the analysis ends, which excludes parameters.</summary>
    private static bool IsEndOfReference(MirMethod method, MirStatement statement) => statement is MirStatement.StorageDead { Local: var id }
        && method.Locals[id.Index] is { Type.IsReference: true, Kind: MirLocalKind.User or MirLocalKind.Temporary };

    private static MirMethod RandomMethod(Random random)
    {
        var integer = MirType.Int32;
        MirType[] types = [integer, MirType.Hold, MirType.Reference(integer, isExclusive: true), MirType.Reference(integer, isExclusive: false)];
        var locals = Enumerable.Range(0, random.Next(1, 12))
            .Select(i => new MirLocal(new LocalId(i), types[random.Next(types.Length)], (MirLocalKind)random.Next(4), null))
            .ToImmutableArray();
        int blocks = random.Next(1, 10);
        return new MirMethod(
            new MethodId(0), "Random", integer, ParameterCount: 0, locals,
            [.. Enumerable.Range(0, blocks).Select(_ => new MirBlock([.. Enumerable.Range(0, random.Next(6)).Select(_ => Statement())], Terminator()))]);

        LocalId Local() => new(random.Next(locals.Length));

        Place Place() => random.Next(2) == 0 ? new Place(Local()) : new Place(Local()).Referent();

        BlockId Block() => new(random.Next(blocks));

        MirStatement Statement() => random.Next(8) switch
        {
            0 or 1 => new MirStatement.Assign(Place(), new MirRvalue.Borrow(Place(), IsExclusive: true)),
            2 => new MirStatement.Assign(Place(), new MirRvalue.Hold(Place())),
            3 => new MirStatement.Assign(Place(), new MirRvalue.Binary(MirBinaryOperator.Add, new MirOperand.Copy(Place()), new MirOperand.Copy(Place()))),
            4 => new MirStatement.Rebind(Local(), Place()),
            5 => new MirStatement.Check(Place()),
            6 => new MirStatement.Write(MirOperand.ConstInt32(1)),
            _ => new MirStatement.StorageDead(Local()),
        };

        MirTerminator Terminator() => random.Next(9) switch
        {
            0 or 1 => new MirTerminator.Goto(Block()),
            2 or 3 or 4 => new MirTerminator.CondBranch(new MirOperand.Copy(Place()), Block(), Block()),
            5 or 6 => Call(),
            7 => new MirTerminator.Return(),
            _ => new MirTerminator.Fail(MirFailure.KeyNotFound),
        };

        // A whole reference is never copied (MirType.IsCopy), so the arguments are moves and parts of places.
        MirTerminator Call() => new MirTerminator.Call(
            new MethodId(0),
            [.. Enumerable.Range(0, random.Next(4)).Select(MirOperand (int _) => random.Next(2) == 0 ? new MirOperand.Move(Local()) : new MirOperand.Copy(new Place(Local()).Referent()))],
            random.Next(3) == 0 ? null : Place(),
            Block(),
            Span: null);
    }
}

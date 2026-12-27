using SafeSharp.Analysis;
using SafeSharp.Frontend.Roslyn;
using SafeSharp.IR;

namespace SafeSharp.UnitTests;

public class OwnershipAnalysisTests
{
    private const string Prelude = """
        sealed class Box { public int Value; public bool Flag; }
        static class Program {
        static int Take(Box b) { b.Flag = b.Value > 0; return b.Value; }
        static int Main() { return F(new Box(), new Box(), true); }
        static int F(Box p, Box q, bool c) {

        """;

    private static readonly int FirstLine = Prelude.Split('\n').Length;

    [Fact]
    public void Frees_owners_at_the_end_of_their_scope_in_reverse_order() =>
        Assert.Equal(
            """
              bb0:
                _5 = new Box(const 0, const false)
                _4 = move _5
                _7 = new Box(const 0, const false)
                _6 = move _7
                drop _6
                _0 = const 0
                drop _4
                drop _2
                drop _1
                return
            """,
            Blocks("Box a = new Box(); { Box b = new Box(); } return 0;"),
            ignoreLineEndingDifferences: true);

    [Fact]
    public void Frees_an_owner_on_the_edge_where_it_was_not_moved() =>
        Assert.Equal(
            """
              bb0:
                _4 = copy _3
                branch copy _4 ? bb1 : bb4
              bb1:
                _5 = move _1
                _6 = call Program.Take(Own<Box>) [move _5] then bb3
              bb2:
                _0 = const 0
                drop _2
                return
              bb3:
                goto bb2
              bb4:
                drop _1
                goto bb2
            """,
            Blocks("if (c) Take(p); return 0;"),
            ignoreLineEndingDifferences: true);

    [Fact]
    public void Frees_an_overwritten_owner_after_evaluating_the_new_one() =>
        Assert.Equal(
            """
              bb0:
                _4 = new Box(const 0, const false)
                drop _1
                _1 = move _4
                _0 = const 0
                drop _2
                drop _1
                return
            """,
            Blocks("p = new Box(); return 0;"),
            ignoreLineEndingDifferences: true);

    [Fact]
    public void Frees_an_overwritten_owner_only_on_the_paths_where_it_is_live() =>
        Assert.Equal(1, Blocks("if (c) Take(p); p = q; return 0;").Split("drop _1\n    goto").Length - 1);

    [Fact]
    public void Frees_several_owners_on_one_edge_in_reverse_order() =>
        Assert.EndsWith("drop _2\n    drop _1\n    goto bb2", Blocks("if (c) { Take(p); Take(q); } return 0;"));

    [Fact]
    public void Frees_the_object_of_the_previous_iteration_on_the_back_edge() =>
        Assert.Equal(
            """
              bb0:
                goto bb1
              bb1:
                _5 = copy _3
                branch copy _5 ? bb2 : bb4
              bb2:
                _6 = new Box(const 0, const false)
                _4 = move _6
                _7 = copy _4.1
                _3 = copy _7
                goto bb3
              bb3:
                drop _4
                goto bb1
              bb4:
                _0 = const 0
                drop _2
                drop _1
                return
            """,
            Blocks("Box a; while (c) { a = new Box(); c = a.Flag; } return 0;"),
            ignoreLineEndingDifferences: true);

    private const string Borrow = "; to keep it, let the method take it with 'in' or 'ref'";

    [Theory]
    // Straight-line code.
    [InlineData("Take(p); return p.Value;", "SS200 1:17 'p' no longer owns an object; it was moved at line 1, column 6" + Borrow)]
    [InlineData("Take(p); p.Value = 1; return 0;", "SS200 1:10 'p' no longer owns an object; it was moved at line 1, column 6" + Borrow)]
    [InlineData("Take(p); return Take(p);", "SS200 1:22 'p' no longer owns an object; it was moved at line 1, column 6" + Borrow)]
    [InlineData("Box a = p; return p.Value;", "SS200 1:19 'p' no longer owns an object; it was moved at line 1, column 9")]
    [InlineData("return Take(p) + p.Value;", "SS200 1:18 'p' no longer owns an object; it was moved at line 1, column 13" + Borrow)]
    // Joins.
    [InlineData("if (c) Take(p); return p.Value;", "SS204 1:24 'p' may not own an object here; it can be moved at line 1, column 13" + Borrow)]
    [InlineData("if (c) Take(p); else Take(p); return p.Value;", "SS200 1:38 'p' no longer owns an object; it was moved at line 1, column 13" + Borrow)]
    [InlineData("if (c && Take(p) > 0) return 1; return p.Value;", "SS204 1:40 'p' may not own an object here; it can be moved at line 1, column 15" + Borrow)]
    [InlineData("if (c) Take(p); Take(q); if (c) return p.Value; return q.Value;",
        "SS204 1:40 'p' may not own an object here; it can be moved at line 1, column 13" + Borrow,
        "SS200 1:56 'q' no longer owns an object; it was moved at line 1, column 22" + Borrow)]
    // Loops: the first iteration moves, the second one finds nothing.
    [InlineData("while (c) Take(p); return 0;", "SS204 1:16 'p' may not own an object here; it can be moved at line 1, column 16" + Borrow)]
    [InlineData("while (p.Flag) Take(p); return 0;",
        "SS204 1:8 'p' may not own an object here; it can be moved at line 1, column 21" + Borrow,
        "SS204 1:21 'p' may not own an object here; it can be moved at line 1, column 21" + Borrow)]
    // The location is the first move in source order, not the last one found.
    [InlineData("Take(p); while (c) { p = new Box(); Take(p); } return p.Value;", "SS200 1:55 'p' no longer owns an object; it was moved at line 1, column 6" + Borrow)]
    [InlineData("Take(p); p = (p); return 0;", "SS200 1:15 'p' no longer owns an object; it was moved at line 1, column 6" + Borrow)]
    [InlineData("if (c) Take(p); p = p; return 0;", "SS204 1:21 'p' may not own an object here; it can be moved at line 1, column 13" + Borrow)]
    public void Rejects(string body, params string[] expected)
    {
        var result = Compile(body);

        Assert.Null(result.Program);
        var errors = result.Diagnostics.Where(d => d.Severity == DiagnosticSeverity.Error);
        Assert.Equal(expected, errors.Select(d => $"{d.Code} {d.Span!.StartLine - FirstLine + 1}:{d.Span.StartColumn} {Relative(d.Message)}"));
    }

    [Theory]
    [InlineData("Take(p); p = q; return p.Value;")]
    [InlineData("p = q; return 0;")]
    [InlineData("p = p; return p.Value;")]
    [InlineData("Box a = new Box(); while (c) a = new Box(); return a.Value;")]
    [InlineData("if (c) Take(p); p = q; return p.Value;")]
    [InlineData("if (c) Take(p); p = new Box(); return p.Value;")]
    [InlineData("if (c) { Take(p); p = q; } else { Take(q); } return p.Value;")]
    [InlineData("while (c) { c = Take(p) > 0; p = new Box(); } return p.Value;")]
    [InlineData("if (c) { Take(p); return 1; } return p.Value;")]
    [InlineData("while (true) { if (c) { return Take(p); } c = p.Flag; }")]
    [InlineData("Box a; if (c) a = p; else a = q; return a.Value;")]
    [InlineData("Box a; if (c) a = p; a = new Box(); return a.Value;")]
    [InlineData("Box a; if (c || true) a = p; return a.Value;")]
    [InlineData("Box a; return 0;")]
    [InlineData("p.Value = Take(q); return p.Value;")]
    public void Accepts(string body)
    {
        var result = Compile(body);

        Assert.DoesNotContain(result.Diagnostics, d => d.Severity == DiagnosticSeverity.Error);
        Assert.NotNull(result.Program);
    }

    [Fact]
    public void Does_not_touch_methods_without_owners()
    {
        var program = RoslynFrontend.Compile("p.cs", "static class Program { static int Main() { int x = 1; return x; } }").Program!.Program;

        Assert.Same(program.Methods[0], OwnershipAnalysis.Run(program).Program!.Methods[0]);
    }

    [Fact]
    public void Fails_as_a_compiler_bug_if_a_temporary_is_used_twice()
    {
        // No source program can do this, so a user diagnostic would hide a lowering bug.
        var box = MirType.Owner(new ClassId(0));
        var temporary = new LocalId(1);
        var program = new MirProgram(
            [new MirClass(new ClassId(0), "Box", [new MirField("Value", MirType.Int32)])],
            [
                new MirMethod(
                    new MethodId(0),
                    "Program.Main()",
                    MirType.Int32,
                    ParameterCount: 0,
                    [
                        new MirLocal(LocalId.Return, MirType.Int32, MirLocalKind.Return, null),
                        new MirLocal(temporary, box, MirLocalKind.Temporary, null),
                        new MirLocal(new LocalId(2), box, MirLocalKind.User, "a"),
                        new MirLocal(new LocalId(3), box, MirLocalKind.User, "b"),
                    ],
                    [
                        new MirBlock(
                            [
                                new MirStatement.Assign(new Place(temporary), new MirRvalue.Construct(new ClassId(0), [MirOperand.ConstInt32(0)])),
                                new MirStatement.Assign(new Place(new LocalId(2)), new MirRvalue.Use(new MirOperand.Move(temporary))),
                                new MirStatement.Assign(new Place(new LocalId(3)), new MirRvalue.Use(new MirOperand.Move(temporary))),
                                new MirStatement.Assign(new Place(LocalId.Return), new MirRvalue.Use(MirOperand.ConstInt32(0))),
                            ],
                            new MirTerminator.Return()),
                    ]),
            ],
            new MethodId(0));
        Assert.Empty(MirVerifier.CheckLowered(program));

        Assert.Throws<InvalidOperationException>(() => OwnershipAnalysis.Run(program));
    }

    [Fact]
    public void Visits_loop_free_code_once()
    {
        // The two paths into each join have different lengths. Visiting a join before both are done repeats the work for
        // everything after it, again at every join.
        string declarations = string.Concat(Enumerable.Range(0, 300).Select(i => $"Box a{i} = new Box(); "));
        string branches = string.Concat(Enumerable.Range(0, 300).Select(i => $"if (a{i}.Flag) {{ Take(a{i}); Take(new Box()); Take(new Box()); }} "));
        var elaborated = Compile($"{declarations}{branches}return 0;").Program!.Program;
        var program = elaborated with { Methods = [.. elaborated.Methods.Select(Undo)] };

        long before = GC.GetAllocatedBytesForCurrentThread();
        Assert.NotNull(OwnershipAnalysis.Run(program).Program);
        Assert.InRange(GC.GetAllocatedBytesForCurrentThread() - before, 0, 20_000_000);

        static MirMethod Undo(MirMethod method) => method with { Blocks = [.. method.Blocks.Select(b => b with { Statements = [.. b.Statements.Select(UndoDrop)] })] };
        static MirStatement UndoDrop(MirStatement statement) => statement is MirStatement.Drop drop ? new MirStatement.StorageDead(drop.Owner) : statement;
    }

    private static FrontendResult Compile(string body) => RoslynFrontend.Compile("p.cs", $"{Prelude}{body} }} }}");

    /// <summary>The blocks of F after elaboration.</summary>
    private static string Blocks(string body)
    {
        var result = Compile(body);
        Assert.NotNull(result.Program);
        string method = MirPrinter.Print(result.Program.Program).ReplaceLineEndings("\n").Split("fn Program.F(")[1];
        return method[method.IndexOf("  bb0:", StringComparison.Ordinal)..].TrimEnd();
    }

    private static string Relative(string message) =>
        message.Replace($"line {FirstLine},", "line 1,", StringComparison.Ordinal);
}

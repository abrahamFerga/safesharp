using SafeSharp.Analysis;
using SafeSharp.Frontend.Roslyn;
using SafeSharp.IR;

namespace SafeSharp.UnitTests;

public class BorrowAnalysisTests
{
    private const string Prelude = """
        sealed class Box { public int Value; public bool Flag; }
        static class Program {
        static int Take(Box b) { b.Flag = b.Value > 0; return b.Value; }
        static int Add(ref int t, int v) { t = t + v; return t; }
        static int Read(scoped in int v) { return v; }
        static int Main() { int x = 1; return F(new Box(), 2, true, ref x); }
        static int F(Box p, int n, bool c, ref int r) {

        """;

    private static readonly int FirstLine = Prelude.Split('\n').Length;

    private static FrontendResult Compile(string body) => RoslynFrontend.Compile("p.cs", $"{Prelude}{body}\n}} }}");

    [Theory]
    [InlineData("ref int a = ref n; return n;",
        "SS208 1:27 'n' cannot be read; the exclusive loan from line 1, column 17 lasts until the end of the block that declares 'a'")]
    [InlineData("ref readonly int a = ref n; n = 1; return a;",
        "SS208 1:29 'n' cannot be assigned; the shared loan from line 1, column 26 lasts until the end of the block that declares 'a'")]
    [InlineData("ref int a = ref n; ref int b = ref n; return 0;",
        "SS202 1:36 'n' cannot be borrowed exclusively; the exclusive loan from line 1, column 17 lasts until the end of the block that declares 'a'")]
    [InlineData("ref int a = ref n; ref readonly int b = ref n; return 0;",
        "SS202 1:45 'n' cannot be borrowed again; the exclusive loan from line 1, column 17 lasts until the end of the block that declares 'a'")]
    [InlineData("return Add(ref n, n);",
        "SS208 1:19 'n' cannot be read; the exclusive loan from line 1, column 16 lasts until the end of the call, assignment or loop that needs it")]
    [InlineData("ref int a = ref p.Value; Take(p); return 0;",
        "SS201 1:31 'p' cannot be moved; the exclusive loan of 'p.Value' from line 1, column 17 lasts until the end of the block that declares 'a'")]

    // An exclusive loan forbids more, so it is the one to report even if a shared loan is older.
    [InlineData("ref readonly int a = ref n; ref int b = ref n; return n;",
        "SS202 1:45 'n' cannot be borrowed exclusively; the shared loan from line 1, column 26 lasts until the end of the block that declares 'a'",
        "SS208 1:55 'n' cannot be read; the exclusive loan from line 1, column 45 lasts until the end of the block that declares 'b'")]
    public void Names_the_access_and_the_loan(string body, params string[] expected) =>
        Assert.Equal(expected, Errors(body).Select(d => $"{d.Code} {d.Span!.StartLine - FirstLine + 1}:{d.Span.StartColumn} {Relative(d.Message)}"));

    [Theory]

    // Every read and write of a root, wherever it is.
    [InlineData("ref int a = ref n; if (n > 1) { return 1; } return 0;", "SS208")]
    [InlineData("ref int a = ref n; while (c && n > 1) { c = false; } return 0;", "SS208")]
    [InlineData("ref int a = ref n; bool b = c || n > 1; return 0;", "SS208")]
    [InlineData("ref int a = ref n; return -n;", "SS208")]
    [InlineData("ref int a = ref n; return Take(new Box()) + n;", "SS208")]
    [InlineData("ref int a = ref n; p.Value = n; return 0;", "SS208")]
    [InlineData("ref int a = ref n; n = Take(p); return 0;", "SS208")]
    [InlineData("ref bool a = ref c; if (c) { return 1; } return 0;", "SS208")]
    [InlineData("ref bool a = ref c; if (!c) { return 1; } return 0;", "SS208")]
    [InlineData("ref bool a = ref p.Flag; if (p.Flag) { return 1; } return 0;", "SS208")]
    [InlineData("ref int a = ref p.Value; return p.Value;", "SS208")]
    [InlineData("ref int a = ref p.Value; p.Value = 1; return 0;", "SS208")]
    [InlineData("ref readonly int a = ref p.Value; p.Value++; return 0;", "SS208")]
    [InlineData("ref int a = ref p.Value; p = new Box(); return 0;", "SS208")]

    // Borrowing an owner borrows everything it owns, and the other way around.
    [InlineData("ref Box a = ref p; return p.Value;", "SS208")]
    [InlineData("ref Box a = ref p; ref int b = ref p.Value; return 0;", "SS202")]
    [InlineData("ref int a = ref p.Value; ref Box b = ref p; return 0;", "SS202")]
    [InlineData("ref readonly Box a = ref p; p.Value = 1; return a.Value;", "SS208")]
    [InlineData("ref readonly Box a = ref p; return Take(p);", "SS201")]
    [InlineData("ref Box a = ref p; p = new Box(); return 0;", "SS208")]

    // A reference is out of use while something is borrowed through it.
    [InlineData("ref int a = ref r; r = 1; return 0;", "SS208")]
    [InlineData("ref int a = ref r; return r;", "SS208")]
    [InlineData("ref int a = ref n; ref int b = ref a; a = 1; return b;", "SS208")]
    [InlineData("ref int a = ref n; ref int b = ref a; return Read(in a);", "SS202")]
    [InlineData("ref Box a = ref p; ref int b = ref a.Value; return a.Value;", "SS208")]
    [InlineData("ref Box a = ref p; ref int b = ref a.Value; a = new Box(); return 0;", "SS208")]

    // The second operand would change the first one after C# evaluated it.
    [InlineData("int[] b = new int[3]; b[Add(ref n, 1)] = n; { ref int[] a = ref b; b[0] = 1; } return 0;", "SS208")]
    [InlineData("var b = new int[3]; ref int a = ref n; return b[n];", "SS208")]
    [InlineData("var b = new int[3]; ref int a = ref n; b[n] = 1; return 0;", "SS208")]
    [InlineData("ref int a = ref n; var b = new int[n]; return 0;", "SS208")]
    [InlineData("var b = new int[3]; ref int a = ref n; ref int d = ref b[n]; return 0;", "SS208")]
    [InlineData("var b = new int[3]; ref int a = ref b[0]; return b.Length;", "SS208")]
    [InlineData("var b = new int[3]; ref int a = ref b[0]; return b[1];", "SS208")]
    [InlineData("var b = new int[3]; ref readonly int a = ref b[0]; b[1] = b.Length; return 0;", "SS208")]
    [InlineData("var b = new int[3]; ref int a = ref b[0]; ref int d = ref b[1]; return 0;", "SS202")]
    [InlineData("var b = new int[3]; ref int a = ref b[0]; var d = b; return 0;", "SS201")]
    [InlineData("ref int a = ref p.Value; p = p; return 0;", "SS201", "SS208")]

    // Loans of arguments.
    [InlineData("return Add(ref n, Add(ref n, 1));", "SS202")]
    [InlineData("return Add(ref n, Read(in n));", "SS202")]
    [InlineData("return Add(ref n, n = 4);", "SS208")]
    [InlineData("return Add(ref n, c && n > 1 ? 1 : 0);", "SS208")]
    [InlineData("return Add(ref p.Value, Take(p));", "SS201")]
    [InlineData("return Add(ref p.Value, p.Value);", "SS208")]

    // Loans that start, end or matter on some paths only.
    [InlineData("ref int a = ref n; if (c) { n = 1; } return 0;", "SS208")]
    [InlineData("ref int a = ref n; while (c) { c = n > 0; } return 0;", "SS208")]
    [InlineData("while (c) { ref int a = ref n; c = a > 0; n = 2; } return n;", "SS208")]
    [InlineData("ref readonly int a = ref n; while (c) { ref int b = ref n; c = false; } return 0;", "SS202")]
    public void Rejects(string body, params string[] expected) =>
        Assert.Equal(expected, Errors(body).Select(d => d.Code).Order(StringComparer.Ordinal));

    [Theory]
    [InlineData("{ ref int a = ref n; a = 3; } return n;")]
    [InlineData("while (c) { ref int a = ref n; a = a + 1; c = a < 5; } return n;")]
    [InlineData("while (c) { { ref int a = ref n; a = a + 1; } c = n < 5; } return n;")]
    [InlineData("if (c) { ref int a = ref n; a = 1; } else { ref int b = ref n; b = 2; } return n;")]
    [InlineData("if (c) { ref int a = ref n; return a; } return n;")]
    [InlineData("ref readonly int a = ref n; ref readonly int b = ref n; return a + b + n + Read(in n);")]
    [InlineData("ref int a = ref n; ref int b = ref p.Value; ref bool d = ref c; a = b; d = a > b; return a;")]
    [InlineData("n = Add(ref n, 1) + Add(ref n, 2) + n; return n;")]
    [InlineData("p.Value = Add(ref p.Value, 1); return p.Value;")]
    [InlineData("int s = Add(ref n, Take(p)); return s + n;")]
    [InlineData("r = r + Add(ref n, r); return r;")]
    [InlineData("{ ref int a = ref p.Value; a = 3; } return Take(p);")]
    [InlineData("Take(p); p = new Box(); ref int a = ref p.Value; return a;")]
    [InlineData("if (c) { Take(p); p = new Box(); } ref int a = ref p.Value; return a;")]
    [InlineData("ref int a = ref n; if (false) { n = 1; } return a;")]
    [InlineData("ref int a = ref n; return a; n = 1;")]
    [InlineData("ref int a = ref p.Value; p.Flag = true; return a;")]
    [InlineData("ref int a = ref p.Value; ref bool b = ref p.Flag; b = a > 1; return a;")]
    [InlineData("{ ref Box a = ref p; a.Value = 1; a = new Box(); } return Take(p);")]
    [InlineData("ref readonly Box a = ref p; ref readonly int b = ref p.Value; return a.Value + b + p.Value;")]
    [InlineData("ref int a = ref r; a = 1; return a;")]
    [InlineData("ref int a = ref n; { ref int b = ref a; b = 1; } a = 2; return Add(ref a, 1);")]
    [InlineData("ref int a = ref n; ref readonly int b = ref a; return a + b;")]
    public void Accepts(string body)
    {
        var result = Compile(body);

        Assert.Empty(Errors(body));
        Assert.NotNull(result.Program);
    }

    [Fact]
    public void Marks_the_end_of_every_reference_scope()
    {
        string mir = MirPrinter.Print(Compile("ref int a = ref p.Value; { ref readonly bool b = ref c; if (b) { return a; } } return r;").Program!.Program);

        // On the early return: b, a and the parameter r, before the object is freed. On the other path b ends first.
        string body = mir[mir.IndexOf("fn Program.F", StringComparison.Ordinal)..];
        Assert.Equal(
            ["borrow exclusive _1.0", "borrow shared _3", "storage_dead _6", "storage_dead _5", "storage_dead _4", "drop _1", "return",
             "storage_dead _6", "storage_dead _5", "storage_dead _4", "drop _1", "return"],
            body.Split('\n').Select(l => l.Trim()).Select(l => l.Contains("borrow", StringComparison.Ordinal) ? l.Split(" = ")[1] : l)
                .Where(l => l.StartsWith("borrow", StringComparison.Ordinal) || l.StartsWith("storage_dead", StringComparison.Ordinal)
                    || l.StartsWith("drop", StringComparison.Ordinal) || l == "return"));
    }

    private static CompilerDiagnostic[] Errors(string body) =>
        [.. Compile(body).Diagnostics.Where(d => d.Severity == DiagnosticSeverity.Error)];

    /// <summary>Makes line numbers in messages relative to the body.</summary>
    private static string Relative(string message) => message.Replace($"line {FirstLine},", "line 1,", StringComparison.Ordinal);

    /// <summary>The frontend moves a variable to a temporary before it changes the type, so no source gets here.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Changing_the_type_of_an_owner_moves_it(bool isExclusive)
    {
        var owner = MirType.Owner(new ClassId(0));
        var nullable = MirType.Nullable(owner);
        Assert.Equal(["SS201"], Run(owner, nullable, new MirRvalue.Wrap(new LocalId(1)), isExclusive));
        Assert.Equal(["SS201"], Run(nullable, owner, new MirRvalue.Unwrap(new LocalId(1)), isExclusive));
    }

    private static IEnumerable<string> Run(MirType from, MirType to, MirRvalue change, bool isExclusive)
    {
        var span = new SourceSpan("p.cs", 1, 1, 1, 2);
        MirLocal[] locals =
        [
            new(LocalId.Return, MirType.Int32, MirLocalKind.Return, null),
            new(new LocalId(1), from, MirLocalKind.Parameter, "from"),
            new(new LocalId(2), MirType.Reference(from, isExclusive), MirLocalKind.User, "reference"),
            new(new LocalId(3), to, MirLocalKind.User, "to"),
        ];
        MirStatement[] statements =
        [
            new MirStatement.Assign(new Place(new LocalId(2)), new MirRvalue.Borrow(new Place(new LocalId(1)), isExclusive), span),
            new MirStatement.Assign(new Place(new LocalId(3)), change, span),
            new MirStatement.StorageDead(new LocalId(2)),
        ];
        var method = new MirMethod(new MethodId(0), "F", MirType.Int32, 1, [.. locals], [new MirBlock([.. statements], new MirTerminator.Return())]);
        var program = new MirProgram([new MirClass(new ClassId(0), "Box", [new MirField("Value", MirType.Int32)])], [method], new MethodId(0));
        return BorrowAnalysis.Run(program).Select(d => d.Code);
    }
}

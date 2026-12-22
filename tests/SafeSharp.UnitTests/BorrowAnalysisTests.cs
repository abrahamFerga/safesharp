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
    [InlineData("ref int a = ref n; int b = n; return a;",
        "SS208 1:28 'n' cannot be read; the exclusive loan from line 1, column 17 is still needed, because 'a' is used at line 1, column 38")]
    [InlineData("ref readonly int a = ref n; n = 1; return a;",
        "SS208 1:29 'n' cannot be assigned; the shared loan from line 1, column 26 is still needed, because 'a' is used at line 1, column 43")]
    [InlineData("ref int a = ref n; ref int b = ref n; a = 1; return 0;",
        "SS202 1:36 'n' cannot be borrowed exclusively; the exclusive loan from line 1, column 17 is still needed, because 'a' is used at line 1, column 39")]
    [InlineData("ref int a = ref n; ref readonly int b = ref n; a++; return 0;",
        "SS202 1:45 'n' cannot be borrowed again; the exclusive loan from line 1, column 17 is still needed, because 'a' is used at line 1, column 48")]
    [InlineData("return Add(ref n, n);",
        "SS208 1:19 'n' cannot be read; the exclusive loan from line 1, column 16 lasts until the end of the call, assignment or loop that needs it")]
    [InlineData("ref int a = ref p.Value; Take(p); return Add(ref a, 1);",
        "SS201 1:31 'p' cannot be moved; the exclusive loan of 'p.Value' from line 1, column 17 is still needed, because 'a' is used at line 1, column 50")]

    // The loan of the variable lasts as long as anything that is derived from the first reference.
    [InlineData("ref Box a = ref p; ref int b = ref a.Value; p = new Box(); return b;",
        "SS208 1:45 'p' cannot be assigned; the exclusive loan from line 1, column 17 is still needed, because 'b' is used at line 1, column 67")]

    // In a loop, the next use can be above.
    [InlineData("ref int a = ref n; while (c) { c = a > 0; n = 1; } return 0;",
        "SS208 1:43 'n' cannot be assigned; the exclusive loan from line 1, column 17 is still needed, because 'a' is used at line 1, column 36")]

    // An exclusive loan forbids more, so it is the one to report even if a shared loan is older.
    [InlineData("ref readonly int a = ref n; ref int b = ref n; int d = n; b = a; return 0;",
        "SS202 1:45 'n' cannot be borrowed exclusively; the shared loan from line 1, column 26 is still needed, because 'a' is used at line 1, column 63",
        "SS208 1:56 'n' cannot be read; the exclusive loan from line 1, column 45 is still needed, because 'b' is used at line 1, column 59")]
    public void Names_the_access_and_the_loan(string body, params string[] expected) =>
        Assert.Equal(expected, Errors(body).Select(d => $"{d.Code} {d.Span!.StartLine - FirstLine + 1}:{d.Span.StartColumn} {Relative(d.Message)}"));

    /// <summary>A loan ends with the last use of its reference. The same program with a later use is wrong.</summary>
    /// <param name="use">What replaces the comment in the program.</param>
    [Theory]

    // Every read and write of a root, wherever it is.
    [InlineData("ref int a = ref n; if (n > 1) { return 1; } /**/ return 0;", "a = 1;", "SS208")]
    [InlineData("ref int a = ref n; while (c && n > 1) { c = false; } /**/ return 0;", "a = 1;", "SS208")]
    [InlineData("ref int a = ref n; bool b = c || n > 1; /**/ return 0;", "a = 1;", "SS208")]
    [InlineData("ref int a = ref n; int d = -n; /**/ return d;", "a = 1;", "SS208")]
    [InlineData("ref int a = ref n; int d = Take(new Box()) + n; /**/ return d;", "a = 1;", "SS208")]
    [InlineData("ref int a = ref n; p.Value = n; /**/ return 0;", "a = 1;", "SS208")]
    [InlineData("ref int a = ref n; n = Take(p); /**/ return 0;", "a = 1;", "SS208")]
    [InlineData("ref bool a = ref c; if (c) { return 1; } /**/ return 0;", "a = false;", "SS208")]
    [InlineData("ref bool a = ref c; if (!c) { return 1; } /**/ return 0;", "a = false;", "SS208")]
    [InlineData("ref bool a = ref p.Flag; if (p.Flag) { return 1; } /**/ return 0;", "a = false;", "SS208")]
    [InlineData("ref int a = ref p.Value; int d = p.Value; /**/ return d;", "a = 1;", "SS208")]
    [InlineData("ref int a = ref p.Value; p.Value = 1; /**/ return 0;", "a = 1;", "SS208")]
    [InlineData("ref readonly int a = ref p.Value; p.Value++; /**/ return 0;", "n = a;", "SS208")]
    [InlineData("ref int a = ref p.Value; p = new Box(); /**/ return 0;", "a = 1;", "SS208")]

    // Borrowing an owner borrows everything it owns, and the other way around.
    [InlineData("ref Box a = ref p; int d = p.Value; /**/ return d;", "a.Value = 1;", "SS208")]
    [InlineData("ref Box a = ref p; ref int b = ref p.Value; /**/ return 0;", "a.Value = 1;", "SS202")]
    [InlineData("ref int a = ref p.Value; ref Box b = ref p; /**/ return 0;", "a = 1;", "SS202")]
    [InlineData("ref readonly Box a = ref p; p.Value = 1; /**/ return 0;", "n = a.Value;", "SS208")]
    [InlineData("ref readonly Box a = ref p; int d = Take(p); /**/ return d;", "n = a.Value;", "SS201")]
    [InlineData("ref Box a = ref p; p = new Box(); /**/ return 0;", "a = new Box();", "SS208")]

    // A reference is out of use while something is borrowed through it.
    [InlineData("ref int a = ref r; r = 1; /**/ return 0;", "a = 1;", "SS208")]
    [InlineData("ref int a = ref r; int d = r; /**/ return d;", "a = 1;", "SS208")]
    [InlineData("ref int a = ref n; ref int b = ref a; a = 1; /**/ return 0;", "n = b;", "SS208")]
    [InlineData("ref int a = ref n; ref int b = ref a; int d = Read(in a); /**/ return d;", "b = 1;", "SS202")]
    [InlineData("ref Box a = ref p; ref int b = ref a.Value; int d = a.Value; /**/ return d;", "b = 1;", "SS208")]
    [InlineData("ref Box a = ref p; ref int b = ref a.Value; a = new Box(); /**/ return 0;", "b = 1;", "SS208")]

    // So is everything on the way to it, even if the references in between are not used again.
    [InlineData("ref int a = ref n; ref int b = ref a; n = 1; /**/ return 0;", "b = 1;", "SS208")]
    [InlineData("ref Box a = ref p; ref Box b = ref a; ref int d = ref b.Value; Take(p); /**/ return 0;", "d = 1;", "SS201")]

    // The second operand would change the first one after C# evaluated it.
    [InlineData("var b = new int[3]; ref int a = ref n; int d = b[n]; /**/ return d;", "a = 1;", "SS208")]
    [InlineData("var b = new int[3]; ref int a = ref n; b[n] = 1; /**/ return 0;", "a = 1;", "SS208")]
    [InlineData("ref int a = ref n; var b = new int[n]; /**/ return 0;", "a = 1;", "SS208")]
    [InlineData("var b = new int[3]; ref int a = ref n; ref int d = ref b[n]; /**/ return 0;", "a = 1;", "SS208")]
    [InlineData("var b = new int[3]; ref int a = ref b[0]; int d = b.Length; /**/ return d;", "a = 1;", "SS208")]
    [InlineData("var b = new int[3]; ref int a = ref b[0]; int d = b[1]; /**/ return d;", "a = 1;", "SS208")]
    [InlineData("var b = new int[3]; ref readonly int a = ref b[0]; b[1] = b.Length; /**/ return 0;", "n = a;", "SS208")]
    [InlineData("var b = new int[3]; ref int a = ref b[0]; ref int d = ref b[1]; /**/ return 0;", "a = 1;", "SS202")]
    [InlineData("var b = new int[3]; ref int a = ref b[0]; var d = b; /**/ return 0;", "a = 1;", "SS201")]
    [InlineData("ref int a = ref p.Value; p = p; /**/ return 0;", "a = 1;", "SS201", "SS208")]

    // Only paths that lead to a use matter.
    [InlineData("ref int a = ref n; if (c) { n = 1; } /**/ return 0;", "a = 1;", "SS208")]
    [InlineData("ref int a = ref n; if (c) { n = 1; /**/ } else { a = 1; } return 0;", "a = 1;", "SS208")]
    [InlineData("ref int a = ref n; if (c) { n = 1; return n; } a = 1; n = 2; /**/ return 0;", "a = 1;", "SS208")]
    [InlineData("ref int a = ref n; while (c) { c = n > 0; } /**/ return 0;", "a = 1;", "SS208")]
    [InlineData("while (c) { ref int a = ref n; c = a > 0; n = 2; /**/ } return n;", "a = 1;", "SS208")]
    [InlineData("ref readonly int a = ref n; while (c) { ref int b = ref n; c = false; } /**/ return 0;", "n = a;", "SS202")]

    // The next iteration uses the reference again, unless the loop ends here.
    [InlineData("ref int a = ref n; while (c) { a++; if (a > 3) { n = 1; /**/ break; } } return n;", "c = a > 0;", "SS208")]
    [InlineData("ref int a = ref n; do { a++; n = 1; /**/ break; } while (c); return n;", "if (n > 5) continue;", "SS208", "SS208")]

    // The same for the reference of a foreach loop.
    [InlineData("var b = new int[3]; foreach (int x in b) { if (x > 0) { b[0] = x; /**/ break; } } return b[0];", "continue;", "SS208")]
    [InlineData("var b = new int[3]; foreach (int x in b) { if (x > 0) { b = new int[1]; /**/ return b[0]; } } return b[0];", "if (c) continue;", "SS208")]
    public void Lasts_until_the_last_use(string body, string use, params string[] expected)
    {
        Assert.Empty(Errors(body));
        Assert.NotNull(Compile(body).Program);
        Assert.Equal(expected, Errors(body.Replace("/**/", use, StringComparison.Ordinal)).Select(d => d.Code).Order(StringComparer.Ordinal));
    }

    [Theory]
    [InlineData("int[] b = new int[3]; { ref int[] a = ref b; b[0] = 1; a[0] = 2; } return 0;", "SS208")]

    // Loans of arguments.
    [InlineData("return Add(ref n, Add(ref n, 1));", "SS202")]
    [InlineData("return Add(ref n, Read(in n));", "SS202")]
    [InlineData("return Add(ref n, n = 4);", "SS208")]
    [InlineData("return Add(ref n, c && n > 1 ? 1 : 0);", "SS208")]
    [InlineData("return Add(ref p.Value, Take(p));", "SS201")]
    [InlineData("return Add(ref p.Value, p.Value);", "SS208")]
    [InlineData("ref int a = ref n; return Add(ref n, a);", "SS202")]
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
    [InlineData("ref int a = ref n; return 0;")]
    [InlineData("ref int a = ref n; a = 1; ref int b = ref n; b = 2; return n;")]
    [InlineData("ref int a = ref n; if (c) { a = 1; } else { n = 2; } n = 3; return n;")]
    [InlineData("for (;;) { ref int a = ref n; if (a > 5) { n = 0; break; } a++; } return n;")]

    // The value is read before the assignment, and the reference is not needed after that.
    [InlineData("ref int a = ref n; n = a + 1; return n;")]
    [InlineData("ref int a = ref n; n = Add(ref a, 1); return n;")]
    public void Accepts(string body)
    {
        var result = Compile(body);

        Assert.Empty(Errors(body));
        Assert.NotNull(result.Program);
    }

    [Fact]
    public void Marks_the_end_of_every_reference()
    {
        string mir = MirPrinter.Print(Compile("ref int a = ref p.Value; { ref readonly bool b = ref c; if (b) { return a; } } return r;").Program!.Program);

        // The condition needs b, and only the early return needs a. The parameter r ends with the method.
        string body = mir[mir.IndexOf("fn Program.F", StringComparison.Ordinal)..];
        string[] statements = ["borrow", "copy *", "storage_dead", "drop", "branch", "bb", "return"];
        Assert.Equal(
            ["bb0:", "borrow exclusive _1.0", "borrow shared _3", "copy *_6", "storage_dead _6", "branch copy _7 ? bb1 : bb2",
             "bb1:", "copy *_5", "storage_dead _5", "storage_dead _4", "drop _1", "return",
             "bb2:", "storage_dead _5", "copy *_4", "storage_dead _4", "drop _1", "return"],
            body.Split('\n').Select(l => l.Trim()).Select(l => l.Contains(" = ", StringComparison.Ordinal) ? l.Split(" = ")[1] : l)
                .Where(l => statements.Any(s => l.StartsWith(s, StringComparison.Ordinal))));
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

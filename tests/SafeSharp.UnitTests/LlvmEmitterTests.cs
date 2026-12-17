using System.Text.RegularExpressions;
using SafeSharp.Backend.LLVM;
using SafeSharp.Frontend.Roslyn;

namespace SafeSharp.UnitTests;

public class LlvmEmitterTests
{
    private const string EveryOperation = """
        static class Program
        {
            static void Nothing(int x, bool b) { }
            static int F(int a, int b, bool c)
            {
                int r = a + b - a * b;
                r = -r;
                bool d = !c;
                if (a == b && a != r || a < b && a <= r || a > b && a >= r) { r = r + 1; } else { Nothing(a, d); }
                while (r > 100 && c == d) { r = r - 1; }
                return r;
            }
            static int Main() { return F(1, 2, true); }
        }
        """;

    private const string EveryOwnerOperation = """
        sealed class Empty { }
        sealed class Mixed { public bool First; public int Second; public bool Third; }
        static class Program
        {
            static Mixed Pass(Mixed m) { m.First = m.Second > 0; m.Third = !m.First; return m; }
            static void Ignore(Empty e) { }
            static int Main()
            {
                var m = Pass(new Mixed());
                Ignore(new Empty());
                if (m.Third) { m.Second = m.Second + 7; }
                return m.Second;
            }
        }
        """;

    private const string EveryReferenceOperation = """
        sealed class Box { public int Value; public bool Flag; }
        static class Program
        {
            static int Set(ref int t, in int s, ref bool f) { t = s; f = !f; return t; }
            static int Main()
            {
                var box = new Box();
                int x = 1;
                bool b = true;
                Set(ref box.Value, in x, ref b);
                ref bool r = ref box.Flag;
                ref readonly int s = ref x;
                r = s > 0;
                return s;
            }
        }
        """;

    [Theory]
    [InlineData(EveryOperation)]
    [InlineData(EveryOwnerOperation)]
    [InlineData(EveryReferenceOperation)]
    public void Never_emits_unjustified_optimizer_assumptions(string source)
    {
        string module = Emit(source);

        string[] forbidden =
        [
            "nsw", "nuw", "exact", "inbounds", "noalias", "readonly", "readnone", "nonnull", "dereferenceable", "align",
            "noundef", "undef", "poison", "unreachable", "mustprogress", "willreturn", "nounwind", "attributes", "!",
        ];
        Assert.All(forbidden, word => Assert.DoesNotMatch($@"(?<![\w.]){Regex.Escape(word)}(?![\w])", module));
    }

    [Fact]
    public void Emits_wrapping_arithmetic_and_signed_comparisons()
    {
        string module = Emit(EveryOperation);

        Assert.All(
            [" = add i32 ", " = sub i32 ", " = mul i32 ", " = sub i32 0, ", " = xor i1 ", "icmp eq i32", "icmp ne i32", "icmp slt i32",
             "icmp sle i32", "icmp sgt i32", "icmp sge i32", "icmp eq i1"],
            instruction => Assert.Contains(instruction, module));
        Assert.DoesNotMatch("icmp u", module);
    }

    [Fact]
    public void Declares_no_external_functions()
    {
        string module = Emit(EveryOperation);

        Assert.DoesNotContain("declare", module);
        Assert.Equal("define i32 @main()", Assert.Single(Regex.Matches(module, @"^define (?!internal).*\(\)", RegexOptions.Multiline)).Value);
    }

    [Fact]
    public void Declares_only_the_heap_functions_if_there_are_classes()
    {
        string module = Emit(EveryOwnerOperation);

        Assert.Equal(
            ["declare ptr @calloc(i64, i64)", "declare void @free(ptr)", "declare void @abort()"],
            module.Split('\n').Where(l => l.StartsWith("declare", StringComparison.Ordinal)));
        Assert.Contains("%\"Empty\" = type { i8 }\n", module);
        Assert.Contains("%\"Mixed\" = type { i8, i32, i8 }\n", module);
    }

    [Fact]
    public void Stores_bools_as_whole_bytes()
    {
        string module = Emit(EveryOwnerOperation);

        Assert.Matches(@"(%r\d+) = getelementptr %""Mixed"", ptr %r\d+, i32 0, i32 2\n  (%r\d+) = zext i1 %r\d+ to i8\n  store i8 \2, ptr \1\n", module);
        Assert.Matches(@"(%r\d+) = load i8, ptr %r\d+\n  %r\d+ = icmp ne i8 \1, 0\n", module);

        // Otherwise a reference to a local would read or write memory next to it.
        Assert.All([module, Emit(EveryOperation), Emit(EveryReferenceOperation)], m => Assert.DoesNotMatch("(alloca|load|store) i1 ?", m));
    }

    [Fact]
    public void Passes_references_as_the_address_of_the_borrowed_place()
    {
        string module = Emit(EveryReferenceOperation);

        Assert.Contains("define internal i32 @\"Program.Set(ref i32,in i32,ref bool)\"(ptr %arg1, ptr %arg2, ptr %arg3) {\n", module);

        // x is local 3; its address is stored in the argument temporary and then passed on.
        string address = Regex.Match(module, @"store ptr %local3, ptr (%local\d+)\n").Groups[1].Value;
        string argument = Regex.Match(module, $@"(%r\d+) = load ptr, ptr {address}\n").Groups[1].Value;
        Assert.Matches($@"call i32 @""Program\.Set\(ref i32,in i32,ref bool\)""\(ptr %r\d+, ptr {argument}, ptr %r\d+\)", module);
    }

    [Fact]
    public void Escapes_names()
    {
        string module = Emit("static class Program { static int Δ() { return 1; } static int Main() { return Δ(); } }", "a\"b\\c.cs");

        Assert.Contains(@"source_filename = ""a\22b\5Cc.cs""", module);
        Assert.Contains(@"define internal i32 @""Program.\CE\94()""()", module);
    }

    private static string Emit(string source, string fileName = "p.cs")
    {
        var result = RoslynFrontend.Compile("p.cs", source);
        Assert.Empty(result.Diagnostics);
        return LlvmEmitter.Emit(result.Program!, fileName);
    }
}

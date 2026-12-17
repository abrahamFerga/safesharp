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

    private const string EveryArrayOperation = """
        static class Program
        {
            static int[] Fill(int[] a, int value) { a[a.Length - 1] = value; return a; }
            static void Add(ref int x, in int y) { x = x + y; }
            static int Main()
            {
                int n = 4;
                var a = Fill(new int[n], 7);
                var b = new int[0];
                Add(ref a[n - 1], in n);
                return a[3];
            }
        }
        """;

    [Theory]
    [InlineData(EveryOperation)]
    [InlineData(EveryOwnerOperation)]
    [InlineData(EveryReferenceOperation)]
    [InlineData(EveryArrayOperation)]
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
            ["declare ptr @calloc(i64, i64)", "declare void @free(ptr)", "declare i32 @_write(i32, ptr, i32)", "declare void @_exit(i32)"],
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
    public void Computes_element_addresses_only_after_the_bounds_check()
    {
        string module = Emit(EveryArrayOperation);

        // The only address computation on elements is in the function that checks the index.
        string element = Regex.Match(module, @"define internal ptr @safesharp_element\(.*?\n}\n", RegexOptions.Singleline).Value;
        Assert.Equal(1, Regex.Count(module, "getelementptr i32"));
        Assert.Matches(@"%valid = icmp ult i32 %index, %length\n  br i1 %valid, label %done, label %invalid\n(.*\n)*done:\n(.*\n)*  %element = getelementptr i32", element);

        // One for the store in Fill, one for the loan and one for the last read.
        Assert.Equal(3, Regex.Count(module, "call ptr @safesharp_element\\("));
    }

    /// <summary>
    /// Tests at run time cannot tell these details from slightly wrong ones without allocating many gigabytes, or
    /// because the C runtime of this platform is more lenient than the C standard.
    /// </summary>
    [Theory]
    [InlineData("%excessive = icmp sgt i32 %length, 2147483591")] // Array.MaxLength
    [InlineData("%count = zext i32 %length to i64\n  %bytes = mul i64 %count, 4\n")]
    [InlineData("%size = select i1 %empty, i64 1, i64 %bytes\n  %elements = call ptr @safesharp_allocate(i64 %size)")]
    [InlineData("call void @_exit(i32 134)")]
    public void Array_allocation_uses_the_documented_limits(string instructions)
    {
        Assert.Equal(2_147_483_591, System.Array.MaxLength);
        Assert.Contains(instructions, Emit(EveryArrayOperation));
    }

    [Fact]
    public void Contains_the_runtime_only_if_the_program_owns_memory()
    {
        Assert.Contains("@calloc", Emit(EveryArrayOperation));
        Assert.Contains("@calloc", Emit(EveryOwnerOperation));
        Assert.DoesNotContain("@calloc", Emit(EveryOperation));
        Assert.DoesNotContain("@safesharp", Emit(EveryOperation));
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

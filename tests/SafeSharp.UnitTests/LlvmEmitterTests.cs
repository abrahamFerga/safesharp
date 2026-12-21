using System.Text.RegularExpressions;
using SafeSharp.Backend.LLVM;
using SafeSharp.Frontend.Roslyn;

namespace SafeSharp.UnitTests;

public class LlvmEmitterTests
{
    private const string ProbeAttributes = "attributes #0 = { \"probe-stack\"=\"inline-asm\" }";

    /// <summary>examples/m1/Return42.cs.</summary>
    private const string Return42 = """
        static class Program
        {
            static int Main() { return 42; }
        }
        """;

    private const string Recursion = """
        static class Program
        {
            static int Fib(int n) { if (n < 2) { return n; } return Fib(n - 1) + Fib(n - 2); }
            static void Ignore(int n) { }
            static int Main() { Ignore(Fib(3)); return Fib(10) - 13; }
        }
        """;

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

    private const string EveryNumber = """
        static class Program
        {
            static long Wide(long a, long b, int n) { return (a / b) ^ (a % b) | (a << n) & (a >> n) + (a >>> n) - ~a; }
            static ulong Unsigned(ulong a, uint b) { return a / b + a % b + (a >> 3) + b / 7u; }
            static double Floating(double a, float b) { return -a * b + a / b - a % b + System.Math.Sqrt(a); }
            static bool Compare(double a, double b) { return a == b | a != b ^ a < b & a <= b | a > b | a >= b; }
            static bool Order(uint a, ulong b) { return a < 3u & b >= 4ul; }
            static int Convert(double a, float b, long c, int d, uint e, char f)
            {
                return (int)a + (int)b + (int)(uint)a + (int)(ulong)b + (int)c + (sbyte)d + (byte)d + (int)(float)d + (int)(double)e + (int)(long)d + f;
            }
            static int Main()
            {
                System.Console.WriteLine($"{Wide(1, 2, 3)} {Unsigned(1, 2)} {Compare(1, 2)}{'x'}");
                System.Console.Write(System.Console.Read());
                return (int)Floating(1.5, 2) + Convert(1, 2, 3, 4, 5, 'a') + (Order(1, 2) ? 1 : 0);
            }
        }
        """;

    private const string EveryTypeDeclaration = """
        enum Color : byte { Red, Green }
        struct Point { public double X; public bool Flag; public Color Color; }
        struct Segment { public Point From, To; public int Length; }
        sealed class Shape
        {
            public Segment[] Segments = new Segment[4];
            public string Name = "shape";
            public Box Box { get; set; }
            public Shape(Box box) { Box = box; }
            public int Count => Segments.Length + Name.Length;
            public Segment this[int i] { get { return Segments[i]; } set { Segments[i] = value; } }
        }
        sealed class Box { public bool Value; }
        static class Program
        {
            static T Last<T>(in T[] items) where T : unmanaged { return items[items.Length - 1]; }
            static int Main()
            {
                var shape = new Shape(new Box { Value = true });
                var segment = shape[1];
                segment.To.Color = Color.Green;
                segment.Length = 3;
                segment.From = new Point { X = 1.5, Flag = shape.Box.Value };
                shape[2] = segment;
                shape.Box = new Box();
                shape.Segments = new Segment[5];
                if (shape.Name == "other" && shape.Name[0] == 's') { return 1; }
                foreach (var item in shape.Segments) { if (item.From.Flag) { return 2; } }
                return shape.Count + Last(in shape.Segments).Length;
            }
        }
        """;

    private const string EveryNullableOperation = """
        sealed class Tree { public int Value; public Leaf? Data; public Tree? Left; public Branch? Right; public int[]? Items; }
        sealed class Branch { public Tree? Down; public Branch? Next; }
        sealed class Leaf { public int Value; }
        static class Program
        {
            static int Walk(ref Tree? t) { int n = 0; while (t != null) { n += t.Value; t = ref t.Left; } return n; }
            static int Read(in Tree? t) => t is null ? 0 : t.Value;
            static Tree New() => new Tree { Value = 1, Items = new int[3] };
            static int Main()
            {
                var t = New();
                var x = t.Left;
                t.Left = new Tree();
                if (x != null && x.Items != null) return x.Items[0] + x.Items.Length;
                foreach (int i in t.Items!) { t.Value += i; }
                return Walk(ref t.Left) + Read(in t) + (t.Data == null ? 1 : 2) + t.Left!.Value;
            }
        }
        """;

    [Theory]
    [InlineData(EveryNullableOperation)]
    [InlineData(EveryOperation)]
    [InlineData(EveryOwnerOperation)]
    [InlineData(EveryReferenceOperation)]
    [InlineData(EveryArrayOperation)]
    [InlineData(EveryNumber)]
    [InlineData(EveryTypeDeclaration)]
    public void Never_emits_unjustified_optimizer_assumptions(string source)
    {
        AssertNoOptimizerAssumptions(Emit(source));
    }

    /// <summary>The stack probes of ADR-0015 are the only attribute, and only on Linux.</summary>
    [Theory]
    [InlineData(Return42)]
    [InlineData(EveryOperation)]
    public void Linux_modules_carry_only_the_stack_probe_attribute(string source)
    {
        string module = Emit(source, NativeTarget.LinuxX64);

        string[] defines = [.. module.Split('\n').Where(l => l.StartsWith("define ", StringComparison.Ordinal))];
        Assert.NotEmpty(defines);
        Assert.All(defines, line => Assert.EndsWith(") #0 {", line));
        Assert.Equal(defines.Length + 1, Regex.Count(module, "#"));
        Assert.EndsWith($"}}\n\n{ProbeAttributes}\n", module);
        Assert.Single(Regex.Matches(module, "^attributes ", RegexOptions.Multiline));

        AssertNoOptimizerAssumptions(module.Replace(") #0 {\n", ") {\n", StringComparison.Ordinal).Replace($"\n{ProbeAttributes}\n", "\n", StringComparison.Ordinal));
    }

    [Fact]
    public void Linux_module_of_Return42()
    {
        string module = Emit(Return42, NativeTarget.LinuxX64, "Return42.cs");

        Assert.StartsWith(
            "source_filename = \"Return42.cs\"\n"
            + "target datalayout = \"e-m:e-p270:32:32-p271:32:32-p272:64:64-i64:64-i128:128-f80:128-n8:16:32:64-S128\"\n"
            + "target triple = \"x86_64-unknown-linux-gnu\"\n",
            module);
        Assert.Contains("\ndefine internal i32 @\"Program.Main()\"() #0 {\n", module);
        Assert.Contains("\ndefine i32 @main() #0 {\nentry:\n  %status = call i32 @\"Program.Main()\"()\n  ret i32 %status\n}\n", module);
        Assert.Equal(2, Regex.Count(module, "^define ", RegexOptions.Multiline));
        Assert.DoesNotContain("declare", module);
    }

    /// <summary>MIR is the same for both targets; ADR-0015 lists the differences that the modules may have.</summary>
    [Theory]
    [InlineData(Return42)]
    [InlineData(EveryOperation)]
    [InlineData(Recursion)]
    public void Both_targets_differ_only_in_the_intended_details(string source)
    {
        string windows = Emit(source, NativeTarget.WindowsX64);
        string linux = Emit(source, NativeTarget.LinuxX64);

        string expected = windows
            .Replace(Header(NativeTarget.WindowsX64), Header(NativeTarget.LinuxX64), StringComparison.Ordinal)
            .Replace(") {\n", ") #0 {\n", StringComparison.Ordinal)
            + $"\n{ProbeAttributes}\n";
        Assert.Equal(expected, linux);

        static string Header(NativeTarget target) =>
            $"target datalayout = \"{target.DataLayout}\"\ntarget triple = \"{target.Triple}\"\n";
    }

    /// <summary>Until step 4 of ADR-0015, a Linux module cannot use the runtime of the Windows C runtime.</summary>
    [Theory]
    [InlineData(EveryOwnerOperation)]
    [InlineData(EveryArrayOperation)]
    [InlineData(EveryNumber)]
    [InlineData(EveryNullableOperation)]
    [InlineData("static class Program { static int Main() { System.Console.Write(1); return 0; } }")]
    [InlineData("static class Program { static int D(int a, int b) { return a / b; } static int Main() { return D(4, 2); } }")]
    public void Linux_modules_fail_closed_if_they_need_the_runtime(string source)
    {
        var error = Assert.Throws<ToolchainException>(() => Emit(source, NativeTarget.LinuxX64));

        Assert.Matches(@"^the native runtime function '\w+' is not implemented for x86_64-unknown-linux-gnu yet \(ADR-0015\)$", error.Message);
    }

    [Fact]
    public void Targets_have_the_layouts_of_llvm_19()
    {
        Assert.Equal(
            ("x86_64-pc-windows-msvc", "e-m:w-p270:32:32-p271:32:32-p272:64:64-i64:64-i128:128-f80:128-n8:16:32:64-S128"),
            (NativeTarget.WindowsX64.Triple, NativeTarget.WindowsX64.DataLayout));
        Assert.Equal(
            ("x86_64-unknown-linux-gnu", "e-m:e-p270:32:32-p271:32:32-p272:64:64-i64:64-i128:128-f80:128-n8:16:32:64-S128"),
            (NativeTarget.LinuxX64.Triple, NativeTarget.LinuxX64.DataLayout));
        Assert.Equal(OperatingSystem.IsWindows() ? NativeTarget.WindowsX64 : NativeTarget.LinuxX64, NativeTargets.Host);
    }

    private static void AssertNoOptimizerAssumptions(string module)
    {
        string[] forbidden =
        [
            "nsw", "nuw", "exact", "inbounds", "noalias", "readonly", "readnone", "nonnull", "dereferenceable", "align",
            "noundef", "undef", "poison", "unreachable", "mustprogress", "willreturn", "nounwind", "attributes", "!",
            "fast", "nnan", "ninf", "nsz", "arcp", "contract", "afn", "reassoc", "disjoint", "nneg", "samesign", "nusw", "tail", "musttail", "immarg",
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
    public void Emits_numeric_operations_without_undefined_results()
    {
        string module = Emit(EveryNumber);

        // Every signed division follows its check, on the same operands.
        Assert.Equal(2, Regex.Count(module, @"call void @safesharp_check_division_64\((i64 %r\d+), i64 (%r\d+)\)\n  %r\d+ = s(div|rem) \1, \2\n"));
        Assert.Equal(2, Regex.Count(module, " s(div|rem) i(32|64) "));
        Assert.Equal(3, Regex.Count(
            module, @"(%r\d+) = icmp eq i\d+ (%r\d+|7), 0\n  call void @safesharp_check_divisor\(i1 \1\)\n  %r\d+ = u(div|rem) i\d+ %r\d+, \2\n"));

        // Shift counts are masked.
        Assert.Equal(3, Regex.Count(module, @"(%r\d+) = and i32 %r\d+, 63\n  (%r\d+) = zext i32 \1 to i64\n  %r\d+ = (shl|ashr|lshr) i64 %r\d+, \2\n"));
        Assert.Contains(" = and i32 3, 63\n", module);

        // Conversions to integers saturate.
        Assert.All(
            ["call i32 @llvm.fptosi.sat.i32.f64(double", "call i32 @llvm.fptosi.sat.i32.f32(float", "call i32 @llvm.fptoui.sat.i32.f64(double",
             "call i64 @llvm.fptoui.sat.i64.f32(float", "fcmp oeq double", "fcmp une double", "fcmp olt double", "fcmp ole double",
             "fcmp ogt double", "fcmp oge double", "icmp ult i32", "icmp uge i64", "fneg double", "frem double", "fpext float", "sitofp i32", "uitofp i32",
             "xor i64 %", "call double @llvm.sqrt.f64(double"],
            instruction => Assert.Contains(instruction, module));
        Assert.DoesNotMatch("fpto[su]i ", module);
        Assert.DoesNotMatch("fcmp u[^n]", module);
    }

    [Fact]
    public void Lays_out_structs_like_memory()
    {
        string module = Emit(EveryTypeDeclaration);

        Assert.Contains("%\"Point\" = type { double, i8, i8 }\n%\"Segment\" = type { %\"Point\", %\"Point\", i32 }\n", module);
        Assert.Contains("%\"Shape\" = type { { ptr, i32 }, { ptr, i32 }, ptr }\n", module);
        Assert.Contains("i64 ptrtoint (ptr getelementptr (%\"Segment\", ptr null, i32 1) to i64))", module);
    }

    [Fact]
    public void Frees_what_an_object_owns_before_the_object()
    {
        string module = Emit(EveryTypeDeclaration);

        string drop = Regex.Match(module, @"define internal void @""drop Shape""\(.*?\n}\n", RegexOptions.Singleline).Value;
        Assert.Equal(["%elements0", "%owner2", "%object"], Regex.Matches(drop, @"call void @free\(ptr (.*)\)").Select(m => m.Groups[1].Value));
        Assert.DoesNotContain("@\"drop Box\"", module);

        // The setter and the assignment to the array store the new owner before they free the old one.
        Assert.Matches(@"(%r\d+) = load ptr, ptr (%r\d+)\n  store ptr %r\d+, ptr \2\n  call void @free\(ptr \1\)\n", module);
        Assert.Matches(
            @"(%r\d+) = load { ptr, i32 }, ptr (%r\d+)\n  store { ptr, i32 } %r\d+, ptr \2\n  (%r\d+) = extractvalue { ptr, i32 } \1, 0\n  call void @free\(ptr \3\)\n",
            module);
    }

    [Fact]
    public void Frees_objects_that_can_contain_each_other_in_a_loop()
    {
        string module = Emit(EveryNullableOperation);

        // One function for both classes, with a list of objects for each. Nothing in it calls another drop function.
        string drop = Regex.Match(module, @"define internal void @""drop [^""]*""\(ptr %object0, ptr %object1\).*?\n}\n", RegexOptions.Singleline).Value;
        Assert.Single(Regex.Matches(module, "define internal void @\"drop "));
        Assert.Equal(["@free"], Regex.Matches(drop, @"call void (@.*?)\(").Select(m => m.Groups[1].Value).Distinct());

        // The link to the next object is read before the object is freed.
        Assert.Matches(@"(%rest\d) = load ptr, ptr %link\d\n  store ptr \1, ptr %pending\d\n(.*\n)*  call void @free\(ptr %current\d\)\n", drop);
        Assert.Contains("%\"Tree\" = type { i32, ptr, ptr, ptr, { ptr, i32 }, ptr }\n", module);
        Assert.Contains("%\"Branch\" = type { ptr, ptr, ptr }\n", module);
        Assert.Contains("%\"Leaf\" = type { i32 }\n", module);
    }

    [Fact]
    public void Checks_for_null_before_every_use_of_an_object()
    {
        string module = Emit(EveryNullableOperation);

        // The source claims that there is an object in t.Left!, and in t.Items! when the loop starts. All other uses are
        // proven.
        Assert.Equal(2, Regex.Count(module, @"call void @safesharp_check_asserted\(ptr %r\d+\)\n"));
        Assert.Matches(@"(%r\d+) = load ptr, ptr (%\w+)\n  call void @safesharp_check_proven\(ptr \1\)\n  (%r\d+) = load ptr, ptr \2\n  %r\d+ = getelementptr %""Tree"", ptr \3, i32 0, i32 0\n", module);

        // Taking an owner out of a field leaves null there.
        Assert.Matches(@"(%r\d+) = getelementptr %""Tree"", ptr %r\d+, i32 0, i32 2\n  %r\d+ = load ptr, ptr \1\n  store ptr zeroinitializer, ptr \1\n", module);
    }

    [Fact]
    public void Declares_no_external_functions()
    {
        string module = Emit(EveryOperation);

        Assert.DoesNotContain("declare", module);
        Assert.Equal("define i32 @main()", Assert.Single(Regex.Matches(module, @"^define (?!internal).*\(\)", RegexOptions.Multiline)).Value);
    }

    [Fact]
    public void Declares_only_what_the_program_uses()
    {
        string module = Emit(EveryOwnerOperation);

        Assert.Equal(
            ["declare ptr @calloc(i64, i64)", "declare void @free(ptr)", "declare i32 @_write(i32, ptr, i32)", "declare void @_exit(i32)"],
            module.Split('\n').Where(l => l.StartsWith("declare", StringComparison.Ordinal)));
        Assert.Equal(
            ["declare i32 @_write(i32, ptr, i32)", "declare i32 @_read(i32, ptr, i32)", "declare void @_exit(i32)", "declare i32 @_setmode(i32, i32)"],
            Emit(EveryNumber).Split('\n').Where(l => l.StartsWith("declare", StringComparison.Ordinal)));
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

        string check = Regex.Match(module, @"define internal i64 @safesharp_check_index\(.*?\n}\n", RegexOptions.Singleline).Value;
        Assert.Matches(@"%valid = icmp ult i32 %index, %length\n  br i1 %valid, label %done, label %invalid\n(.*\n)*done:\n(.*\n)*  ret i64 %offset", check);

        // One for the store in Fill, one for the loan and one for the last read.
        Assert.Equal(3, Regex.Count(module, "getelementptr i32"));
        Assert.Equal(3, Regex.Count(module, @"(%r\d+) = call i64 @safesharp_check_index\(i32 %r\d+, i32 %r\d+\)\n  %r\d+ = getelementptr i32, ptr %r\d+, i64 \1\n"));
    }

    /// <summary>
    /// Tests at run time cannot tell these details from slightly wrong ones without allocating many gigabytes, or
    /// because the C runtime of this platform is more lenient than the C standard.
    /// </summary>
    [Theory]
    [InlineData("%excessive = icmp sgt i32 %length, 2147483591")] // Array.MaxLength
    [InlineData("%count = zext i32 %length to i64\n  %bytes = mul i64 %count, %element_size\n")]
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

    [Fact]
    public void Shares_equal_texts()
    {
        string module = Emit("static class Program { static int Main() { System.Console.Write(\"ab\"); return \"ab\" == \"c\" ? 1 : 0; } }");

        Assert.Contains("@text.0 = private constant [2 x i16] [i16 97, i16 98]\n", module);
        Assert.DoesNotContain("@text.1 =", module); // The comparison is constant.
    }

    /// <summary>The tests above this helper describe the Windows module and its C runtime.</summary>
    private static string Emit(string source, string fileName = "p.cs") => Emit(source, NativeTarget.WindowsX64, fileName);

    private static string Emit(string source, NativeTarget target, string fileName = "p.cs")
    {
        var result = RoslynFrontend.Compile("p.cs", source);
        Assert.Empty(result.Diagnostics);
        return LlvmEmitter.Emit(result.Program!, fileName, target);
    }
}

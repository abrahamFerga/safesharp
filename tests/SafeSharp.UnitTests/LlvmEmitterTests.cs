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
    [InlineData(EveryNumber)]
    [InlineData(EveryOwnerOperation)]
    [InlineData(EveryArrayOperation)]
    [InlineData(EveryNullableOperation)]
    public void Linux_modules_carry_only_the_stack_probe_attribute(string source)
    {
        string module = Emit(source, NativeTarget.LinuxX64);

        string[] defines = [.. module.Split('\n').Where(l => l.StartsWith("define ", StringComparison.Ordinal))];
        Assert.NotEmpty(defines);
        Assert.All(defines, line => Assert.EndsWith(line.Contains("@safesharp_fail(", StringComparison.Ordinal) ? ") noinline #0 {" : ") #0 {", line));
        Assert.Equal(defines.Length + 1, Regex.Count(module, "#"));
        Assert.EndsWith($"}}\n\n{ProbeAttributes}\n", module);
        Assert.Single(Regex.Matches(module, "^attributes ", RegexOptions.Multiline));

        AssertNoOptimizerAssumptions(module.Replace(" #0 {\n", " {\n", StringComparison.Ordinal).Replace($"\n{ProbeAttributes}\n", "\n", StringComparison.Ordinal));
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
        Assert.Contains(
            "\ndefine i32 @main() #0 {\nentry:\n  call void @safesharp_ignore_broken_pipe()\n"
            + "  %status = call i32 @safesharp_run_main_thread(ptr @safesharp_main_thread)\n  ret i32 %status\n}\n",
            module);
        Assert.Contains(
            "\ndefine internal ptr @safesharp_main_thread(ptr %status) #0 {\nentry:\n  %result = call i32 @\"Program.Main()\"()\n"
            + "  store i32 %result, ptr %status\n  ret ptr null\n}\n",
            module);
        Assert.Equal(MinimalDeclarations, Declarations(module));
    }

    /// <summary>The functions of glibc that start the thread of a Linux program. Declared before their users.</summary>
    private static readonly string[] ThreadDeclarations =
    [
        "declare i32 @pthread_attr_init(ptr)", "declare i32 @pthread_attr_setstacksize(ptr, i64)",
        "declare i32 @pthread_attr_setguardsize(ptr, i64)", "declare i32 @pthread_create(ptr, ptr, ptr, ptr)",
        "declare i32 @pthread_join(i64, ptr)",
    ];

    /// <summary>The declarations of a Linux program that only computes: the thread of the program and its failure.</summary>
    private static readonly string[] MinimalDeclarations =
    [
        "declare void @_exit(i32)", "declare i64 @write(i32, ptr, i64)", "declare ptr @signal(i32, ptr)",
        "declare ptr @__errno_location()", "declare i32 @poll(ptr, i64, i32)", .. ThreadDeclarations,
    ];

    [Fact]
    public void Linux_thread_of_a_program_without_a_status_returns_0()
    {
        string module = Emit("static class Program { static void Main() { } }", NativeTarget.LinuxX64);

        Assert.Contains(
            "\ndefine internal ptr @safesharp_main_thread(ptr %status) #0 {\nentry:\n  call void @\"Program.Main()\"()\n"
            + "  store i32 0, ptr %status\n  ret ptr null\n}\n",
            module);
        Assert.Contains("  %status = call i32 @safesharp_run_main_thread(ptr @safesharp_main_thread)\n  ret i32 %status\n}\n", module);
    }

    /// <summary>
    /// ADR-0015, step 5: the main thread's stack depends on ulimit -s, so the program runs on a thread with the 64 MiB of
    /// ADR-0010 and a guard of 64 KiB. Every call is checked, and a failure ends the program before any of its code runs.
    /// </summary>
    [Fact]
    public void Linux_programs_run_on_a_thread_with_the_stack_of_windows()
    {
        string module = Emit(Return42, NativeTarget.LinuxX64);
        string run = Regex.Match(module, @"\ndefine internal i32 @safesharp_run_main_thread\(ptr %program\) #0 \{\n.*?\n}\n", RegexOptions.Singleline).Value;

        // The whole function: each call, its arguments, and the check of its result, which a Windows host can test only here.
        // [4 x i128] has 64 bytes, aligned to 16 by i128:128 of the layout; pthread_attr_t has 56 and needs 8.
        Assert.Equal(
            """

            define internal i32 @safesharp_run_main_thread(ptr %program) #0 {
            entry:
              %options = alloca [4 x i128]
              %thread = alloca i64
              %status = alloca i32
              %initialized = call i32 @pthread_attr_init(ptr %options)
              %initialized_ok = icmp eq i32 %initialized, 0
              br i1 %initialized_ok, label %size, label %failed
            size:
              %sized = call i32 @pthread_attr_setstacksize(ptr %options, i64 67108864)
              %sized_ok = icmp eq i32 %sized, 0
              br i1 %sized_ok, label %guard, label %failed
            guard:
              %guarded = call i32 @pthread_attr_setguardsize(ptr %options, i64 65536)
              %guarded_ok = icmp eq i32 %guarded, 0
              br i1 %guarded_ok, label %create, label %failed
            create:
              %created = call i32 @pthread_create(ptr %thread, ptr %options, ptr %program, ptr %status)
              %created_ok = icmp eq i32 %created, 0
              br i1 %created_ok, label %join, label %failed
            join:
              %handle = load i64, ptr %thread
              %joined = call i32 @pthread_join(i64 %handle, ptr null)
              %joined_ok = icmp eq i32 %joined, 0
              br i1 %joined_ok, label %done, label %failed
            done:
              %result = load i32, ptr %status
              ret i32 %result
            failed:
              call void @safesharp_fail_thread_not_started(ptr null)
              br label %failed
            }

            """,
            run);
        string message = "safesharp: cannot start the main thread\\0A";
        Assert.Contains($"@safesharp_message_thread_not_started = private constant [{message.Length - 2} x i8] c\"{message}\"\n", module);
        Assert.DoesNotContain("mallopt", module);
    }

    /// <summary>
    /// On a thread other than the first, glibc's malloc would create an arena of its own, which first maps 128 MiB without
    /// access; under a lower RLIMIT_AS each allocation then falls back to mmap, and the program soon runs out of memory. A
    /// program that allocates therefore keeps the one heap of the first thread (ADR-0015, step 5). An allocator that does
    /// not know the option returns 0, which is ignored (ADR-0029, 2.15).
    /// </summary>
    [Fact]
    public void Linux_programs_that_allocate_use_one_heap()
    {
        string module = Emit(EveryOwnerOperation, NativeTarget.LinuxX64);

        Assert.Contains(
            "\ndefine i32 @main() #0 {\nentry:\n  call void @safesharp_ignore_broken_pipe()\n  call void @safesharp_use_one_heap()\n"
            + "  %status = call i32 @safesharp_run_main_thread(ptr @safesharp_main_thread)\n",
            module);
        Assert.Contains(
            """

            define internal void @safesharp_use_one_heap() #0 {
            entry:
              %ignored = call i32 @mallopt(i32 -8, i32 1)
              ret void
            }

            """,
            module);
        Assert.Contains("declare i32 @mallopt(i32, i32)\n", module);
        Assert.Contains("call void @safesharp_use_one_heap()", Emit(EveryArrayOperation, NativeTarget.LinuxX64));
    }

    /// <summary>
    /// ADR-0019 on Linux: an error of the system when writing the output or reading the input ends the program with a
    /// message and 134, as .NET ends with an IOException. A closed pipe is no error, and an error while writing the message
    /// of a failure is ignored. On a Windows host this text is the only check of the Linux runtime's errors.
    /// </summary>
    [Fact]
    public void Linux_errors_of_writing_and_reading_are_failures()
    {
        string module = Emit(EveryNumber, NativeTarget.LinuxX64);

        Assert.Contains(
            """

            define internal void @safesharp_write_bytes(ptr %bytes, i32 %length) #0 {
            entry:
              %count = zext i32 %length to i64
              %descriptor = load i32, ptr @safesharp_descriptor
              %written = call i1 @safesharp_write_all(i32 %descriptor, ptr %bytes, i64 %count)
              br i1 %written, label %done, label %failed
            done:
              ret void
            failed:
              call void @safesharp_fail_cannot_write(ptr null)
              br label %failed
            }

            """,
            module);
        Assert.Contains(
            """

            define internal void @safesharp_fail(ptr %message, i32 %length, ptr %at) noinline #0 {
            entry:
              %buffer = alloca [512 x i8]
              %size = call i32 @safesharp_add_place(ptr %buffer, ptr %message, i32 %length, ptr %at)
              %count = zext i32 %size to i64
              %ignored = call i1 @safesharp_write_all(i32 2, ptr %buffer, i64 %count)
              br label %exit
            exit:
              call void @_exit(i32 134)
              br label %exit
            }

            """,
            module);

        string writeAll = Function(module, "safesharp_write_all");
        Assert.StartsWith("\ndefine internal i1 @safesharp_write_all(i32 %descriptor, ptr %bytes, i64 %length) #0 {\n", writeAll);
        Assert.Contains("  %progress = icmp sgt i64 %written, 0\n  br i1 %progress, label %advance, label %stopped\n", writeAll);
        Assert.Contains("advance:\n  %advanced = add i64 %offset, %written\n  br label %next\n", writeAll); // the rest follows
        Assert.Contains("  %failed = icmp slt i64 %written, 0\n  br i1 %failed, label %error, label %refused\n", writeAll); // write of 0
        Assert.Contains("  %interrupted = icmp eq i32 %code, 4\n  br i1 %interrupted, label %repeat, label %blocked\n", writeAll);
        Assert.Contains("  %busy = icmp eq i32 %code, 11\n  br i1 %busy, label %wait, label %closed\n", writeAll);
        Assert.Contains("  br i1 %ready, label %waited, label %refused\n", writeAll); // poll failed
        Assert.Contains("closed:\n  %broken = icmp eq i32 %code, 32\n  br i1 %broken, label %done, label %refused\n", writeAll);
        Assert.Contains("done:\n  ret i1 true\nrefused:\n  ret i1 false\n}\n", writeAll);
        Assert.Equal(1, Regex.Count(writeAll, "ret i1 true"));

        Assert.Contains(
            """

            define internal i1 @safesharp_wait_for_output(i32 %descriptor) #0 {
            entry:
              %request = alloca { i32, i16, i16 }
              br label %wait
            wait:
              %events = getelementptr { i32, i16, i16 }, ptr %request, i32 0, i32 1
              %occurred = getelementptr { i32, i16, i16 }, ptr %request, i32 0, i32 2
              store i32 %descriptor, ptr %request
              store i16 4, ptr %events
              store i16 0, ptr %occurred
              %result = call i32 @poll(ptr %request, i64 1, i32 -1)
              %failed = icmp slt i32 %result, 0
              br i1 %failed, label %error, label %ready
            error:
              %code = call i32 @safesharp_error_number()
              %interrupted = icmp eq i32 %code, 4
              br i1 %interrupted, label %wait, label %give_up
            give_up:
              ret i1 false
            ready:
              ret i1 true
            }

            """,
            module);

        Assert.Contains("  store i32 %received, ptr @safesharp_input_length\n  store i32 0, ptr @safesharp_input_position\n  br label %ready\n", Function(module, "safesharp_fill_input"));
        Assert.Contains(
            """
            end:
              ret i32 -1
            look:
              %position = load i32, ptr @safesharp_input_position
              %offset = zext i32 %position to i64
              %source = getelementptr i8, ptr @safesharp_input, i64 %offset
              %byte = load i8, ptr %source
              %character = zext i8 %byte to i32
              ret i32 %character

            """,
            Function(module, "safesharp_peek_input"));
        string read = Function(module, "safesharp_fill_input");
        Assert.Contains(
            "  %count = call i64 @read(i32 0, ptr @safesharp_input, i64 4096)\n  %any = icmp sgt i64 %count, 0\n"
            + "  br i1 %any, label %filled, label %nothing\nnothing:\n  %failed = icmp slt i64 %count, 0\n"
            + "  br i1 %failed, label %error, label %end\nerror:\n  %code = call i32 @safesharp_error_number()\n"
            + "  %interrupted = icmp eq i32 %code, 4\n  br i1 %interrupted, label %fill, label %unreadable\n"
            + "unreadable:\n  call void @safesharp_fail_cannot_read(ptr null)\n  br label %unreadable\nend:\n  ret i1 false\n",
            read);

        foreach (string message in new[] { "safesharp: cannot write the output\\0A", "safesharp: cannot read the input\\0A" })
        {
            Assert.Contains($" = private constant [{message.Length - 2} x i8] c\"{message}\"\n", module);
        }
    }

    private static string Function(string module, string name) =>
        Regex.Match(module, $@"\ndefine internal [^\n]*@{name}\(.*?\n}}\n", RegexOptions.Singleline).Value;

    /// <summary>What every Windows program declares, after the functions of the C runtime (ADR-0010).</summary>
    private const string StackGuarantee = "declare i32 @SetThreadStackGuarantee(ptr)";

    /// <summary>
    /// ADR-0010: without it, too little of the stack can be left for handling its overflow, and the program ends with an
    /// access violation instead. The result is ignored: if Windows refuses, the program runs as it would without the call.
    /// </summary>
    [Theory]
    [InlineData(Return42, "  %status = call i32 @\"Program.Main()\"()\n  ret i32 %status\n")]
    [InlineData("static class Program { static void Main() { } }", "  call void @\"Program.Main()\"()\n  ret i32 0\n")]
    [InlineData(
        "static class Program { static void Main() { System.Console.Write(1); } }",
        "  call void @safesharp_set_binary_mode()\n  call void @\"Program.Main()\"()\n  ret i32 0\n")]
    public void Windows_programs_first_keep_stack_for_its_overflow(string source, string rest)
    {
        string module = Emit(source);

        Assert.Contains($"\ndefine i32 @main() {{\nentry:\n  call void @safesharp_keep_stack_for_overflow()\n{rest}}}\n", module);
        Assert.Contains(
            """

            declare i32 @SetThreadStackGuarantee(ptr)

            define internal void @safesharp_keep_stack_for_overflow() {
            entry:
              %size = alloca i32
              store i32 20480, ptr %size
              %kept = call i32 @SetThreadStackGuarantee(ptr %size)
              ret void
            }

            """,
            module);
        Assert.DoesNotContain("SetThreadStackGuarantee", Emit(source, NativeTarget.LinuxX64));
    }

    /// <summary>What a Windows program that writes or reads declares for ADR-0019, after the function of ADR-0010.</summary>
    private static readonly string[] WindowsErrorDeclarations =
        ["declare ptr @GetStdHandle(i32)", "declare i32 @WriteFile(ptr, ptr, i32, ptr, ptr)", "declare i32 @_get_doserrno(ptr)"];

    /// <summary>
    /// ADR-0019 on Windows, as .NET 10 does there (ConsolePal.Windows.cs, measured on Windows): before the first write, a
    /// standard output whose handle is missing or refuses a write of zero bytes drops all output; a missing standard input
    /// is the end of the input. Then a closed pipe (109, 232, 233 when writing; 0, 109, 232 when reading) is ignored or the
    /// end of the input, and every other error ends the program with a message and 134. This text is the only check of
    /// these functions on a Linux host.
    /// </summary>
    [Fact]
    public void Windows_errors_of_writing_and_reading_are_failures_as_on_dotnet()
    {
        string module = Emit(EveryNumber);

        Assert.Contains(
            """

            define internal void @safesharp_write_bytes(ptr %bytes, i32 %length) {
            entry:
              %usable = call i1 @safesharp_output_usable()
              br i1 %usable, label %check, label %done
            check:
              %empty = icmp eq i32 %length, 0
              br i1 %empty, label %done, label %write
            write:
              %descriptor = load i32, ptr @safesharp_descriptor
              %written = call i32 @_write(i32 %descriptor, ptr %bytes, i32 %length)
              %complete = icmp sge i32 %written, %length
              br i1 %complete, label %done, label %stopped
            stopped:
              %failed = icmp slt i32 %written, 0
              br i1 %failed, label %error, label %refused
            error:
              %code = call i32 @safesharp_system_error()
              %broken = icmp eq i32 %code, 109
              %closing = icmp eq i32 %code, 232
              %disconnected = icmp eq i32 %code, 233
              %either = or i1 %broken, %closing
              %closed = or i1 %either, %disconnected
              br i1 %closed, label %done, label %refused
            refused:
              call void @safesharp_fail_cannot_write(ptr null)
              br label %refused
            done:
              ret void
            }

            """,
            module);
        Assert.Contains(
            """

            define internal i1 @safesharp_fill_input() {
            entry:
              %position = load i32, ptr @safesharp_input_position
              %length = load i32, ptr @safesharp_input_length
              %available = icmp ult i32 %position, %length
              br i1 %available, label %ready, label %check
            check:
              %usable = call i1 @safesharp_input_usable()
              br i1 %usable, label %fill, label %end
            fill:
              %count = call i32 @_read(i32 0, ptr @safesharp_input, i32 4096)
              %any = icmp sgt i32 %count, 0
              br i1 %any, label %filled, label %nothing
            nothing:
              %failed = icmp slt i32 %count, 0
              br i1 %failed, label %error, label %end
            error:
              %code = call i32 @safesharp_system_error()
              %broken = icmp eq i32 %code, 109
              %closing = icmp eq i32 %code, 232
              %ended = or i1 %broken, %closing
              br i1 %ended, label %end, label %unreadable
            unreadable:
              call void @safesharp_fail_cannot_read(ptr null)
              br label %unreadable
            filled:
              store i32 %count, ptr @safesharp_input_length
              store i32 0, ptr @safesharp_input_position
              br label %ready
            end:
              ret i1 false
            ready:
              ret i1 true
            }
            """,
            module);
        Assert.Contains(
            """

            define internal i32 @safesharp_system_error() {
            entry:
              %code = alloca i32
              store i32 0, ptr %code
              %status = call i32 @_get_doserrno(ptr %code)
              %value = load i32, ptr %code
              ret i32 %value
            }

            define internal ptr @safesharp_standard_handle(i32 %device) {
            entry:
              %handle = call ptr @GetStdHandle(i32 %device)
              %address = ptrtoint ptr %handle to i64
              %invalid = icmp eq i64 %address, -1
              %result = select i1 %invalid, ptr null, ptr %handle
              ret ptr %result
            }

            @safesharp_output_state = internal global [2 x i32] zeroinitializer

            define internal i1 @safesharp_output_usable() {
            entry:
              %probe = alloca i8
              %count = alloca i32
              %descriptor = load i32, ptr @safesharp_descriptor
              %index = sub i32 %descriptor, 1
              %state_address = getelementptr i32, ptr @safesharp_output_state, i32 %index
              %state = load i32, ptr %state_address
              %unknown = icmp eq i32 %state, 0
              br i1 %unknown, label %check, label %known
            check:
              %device = sub i32 -10, %descriptor
              %handle = call ptr @safesharp_standard_handle(i32 %device)
              %missing = icmp eq ptr %handle, null
              br i1 %missing, label %unusable, label %test
            test:
              store i8 65, ptr %probe
              %result = call i32 @WriteFile(ptr %handle, ptr %probe, i32 0, ptr %count, ptr null)
              %succeeded = icmp ne i32 %result, 0
              br i1 %succeeded, label %usable, label %unusable
            usable:
              store i32 1, ptr %state_address
              ret i1 true
            unusable:
              store i32 2, ptr %state_address
              ret i1 false
            known:
              %ready = icmp eq i32 %state, 1
              ret i1 %ready
            }

            @safesharp_input_state = internal global i32 0

            define internal i1 @safesharp_input_usable() {
            entry:
              %state = load i32, ptr @safesharp_input_state
              %unknown = icmp eq i32 %state, 0
              br i1 %unknown, label %check, label %known
            check:
              %handle = call ptr @safesharp_standard_handle(i32 -10)
              %present = icmp ne ptr %handle, null
              %next = select i1 %present, i32 1, i32 2
              store i32 %next, ptr @safesharp_input_state
              ret i1 %present
            known:
              %ready = icmp eq i32 %state, 1
              ret i1 %ready
            }

            """,
            module);
        foreach (string message in new[] { "safesharp: cannot write the output\\0A", "safesharp: cannot read the input\\0A" })
        {
            Assert.Contains($" = private constant [{message.Length - 2} x i8] c\"{message}\"\n", module);
        }

        // The message of a failure is still written once, and its errors are ignored.
        Assert.Contains("  %written = call i32 @_write(i32 2, ptr %buffer, i32 %size)\n  br label %exit\n", module);
    }

    /// <summary>A program that only fails, and does not write or read, needs nothing of ADR-0019 on Windows.</summary>
    [Fact]
    public void Windows_programs_that_do_not_write_or_read_do_not_check_the_handles()
    {
        string module = Emit("static class Program { static int D(int a, int b) { return a / b; } static int Main() { return D(4, 2); } }");

        Assert.DoesNotContain("GetStdHandle", module);
        Assert.DoesNotContain("_get_doserrno", module);
        Assert.Contains("declare i32 @_write(i32, ptr, i32)", module);
    }

    /// <summary>All of the Windows runtime at once, also functions that no program above needs.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Windows_runtime_is_complete_and_calls_only_what_it_declares(bool hasThreads)
    {
        var runtime = new LlvmRuntime(NativeTarget.WindowsX64, hasThreads);
        foreach (string name in LlvmRuntime.Names(NativeTarget.WindowsX64))
        {
            runtime.Use(name);
        }

        var text = new System.Text.StringBuilder();
        runtime.Emit(text);
        string module = text.ToString();

        Assert.Equal(
            ["declare ptr @calloc(i64, i64)", "declare void @free(ptr)", "declare i32 @_write(i32, ptr, i32)", "declare i32 @_read(i32, ptr, i32)", "declare void @_exit(i32)", "declare i32 @_setmode(i32, i32)", StackGuarantee, .. WindowsErrorDeclarations,
                "declare ptr @GetEnvironmentStringsW()", "declare i32 @FreeEnvironmentStringsW(ptr)", "declare i32 @CompareStringOrdinal(ptr, i32, ptr, i32, i32)",
                "declare i64 @GetTickCount64()", "declare i32 @QueryPerformanceCounter(ptr)", "declare i32 @QueryPerformanceFrequency(ptr)",
                "declare ptr @GetCurrentProcess()", "declare i32 @GetProcessAffinityMask(ptr, ptr, ptr)", "declare i32 @rand_s(ptr)",
                "declare void @Sleep(i32)", "declare void @AcquireSRWLockExclusive(ptr)", "declare void @ReleaseSRWLockExclusive(ptr)", "declare i32 @SleepConditionVariableSRW(ptr, ptr, i32, i32)",
                "declare void @WakeAllConditionVariable(ptr)", "declare i32 @GetCurrentThreadId()", "declare i64 @_beginthreadex(ptr, i32, ptr, ptr, i32, ptr)", "declare i32 @WaitForSingleObject(ptr, i32)",
                "declare i32 @WSAStartup(i16, ptr)", "declare i32 @WSAGetLastError()", "declare i64 @WSASocketW(i32, i32, i32, ptr, i32, i32)",
                "declare i32 @setsockopt(i64, i32, i32, ptr, i32)", "declare i32 @bind(i64, ptr, i32)", "declare i32 @listen(i64, i32)", "declare i32 @getsockname(i64, ptr, ptr)",
                "declare i64 @accept(i64, ptr, ptr)", "declare i32 @ioctlsocket(i64, i32, ptr)", "declare i32 @WSAPoll(ptr, i32, i32)",
                "declare i32 @connect(i64, ptr, i32)", "declare i32 @select(i32, ptr, ptr, ptr, ptr)", "declare i32 @getsockopt(i64, i32, i32, ptr, ptr)", "declare i32 @shutdown(i64, i32)", "declare i32 @recv(i64, ptr, i32, i32)",
                "declare i32 @send(i64, ptr, i32, i32)", "declare i32 @closesocket(i64)",
                "declare ptr @CreateFileW(ptr, i32, i32, ptr, i32, i32, ptr)", "declare i32 @ReadFile(ptr, ptr, i32, ptr, ptr)", "declare i32 @CloseHandle(ptr)", "declare i32 @GetLastError()", "declare i32 @GetFullPathNameW(ptr, i32, ptr, ptr)"],
            Declarations(module));
        AssertCallsOnlyWhatExists(module);
        AssertNoOptimizerAssumptions(module);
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

        // The runtime, which differs by target, and main, which starts the program on a thread on Linux, are checked above.
        string expected = WithoutRuntimeAndMain(windows)
            .Replace(Header(NativeTarget.WindowsX64), Header(NativeTarget.LinuxX64), StringComparison.Ordinal)
            .Replace(") {\n", ") #0 {\n", StringComparison.Ordinal)
            + $"{ProbeAttributes}\n";
        Assert.Equal(expected, WithoutRuntimeAndMain(linux));
        Assert.Contains("  %status = call i32 @safesharp_run_main_thread(ptr @safesharp_main_thread)\n", linux);
        Assert.DoesNotContain("@safesharp_main_thread", windows);

        static string Header(NativeTarget target) =>
            $"target datalayout = \"{target.DataLayout}\"\ntarget triple = \"{target.Triple}\"\n";
    }

    /// <summary>The module without declarations, runtime functions, their constants and main, and without empty lines.</summary>
    private static string WithoutRuntimeAndMain(string module) => Regex.Replace(
        Regex.Replace(
            module,
            @"^(declare [^\n]*\n|@safesharp_[^\n]*\n|define (internal )?[^\n]*@(main|safesharp_\w+)\([^\n]*\{\n.*?\n}\n)",
            "",
            RegexOptions.Multiline | RegexOptions.Singleline),
        "\n\n+",
        "\n");

    /// <summary>As Environment.NewLine of .NET on each target. The same MIR gives both (ADR-0015).</summary>
    [Fact]
    public void Each_target_ends_a_line_like_dotnet_on_it()
    {
        const string Source = "static class Program { static int Main() { System.Console.WriteLine(\"a\"); System.Console.Write(\"\\n\"); return 0; } }";

        Assert.Contains(
            "\n@text.0 = private constant { i64, [1 x i16] } { i64 0, [1 x i16] [i16 97] }\n@text.1 = private constant { i64, [2 x i16] } { i64 0, [2 x i16] [i16 13, i16 10] }\n@text.2 = private constant { i64, [1 x i16] } { i64 0, [1 x i16] [i16 10] }\n",
            Emit(Source, NativeTarget.WindowsX64));
        string linux = Emit(Source, NativeTarget.LinuxX64);
        Assert.Contains("\n@text.0 = private constant { i64, [1 x i16] } { i64 0, [1 x i16] [i16 97] }\n@text.1 = private constant { i64, [1 x i16] } { i64 0, [1 x i16] [i16 10] }\n", linux);
        Assert.DoesNotContain("@text.2", linux); // The program's own "\n" is the same text.
        Assert.DoesNotContain("i16 13", linux);
    }

    /// <summary>The runtime on glibc of ADR-0015 calls nothing of the Windows C runtime.</summary>
    [Theory]
    [InlineData(EveryOwnerOperation)]
    [InlineData(EveryArrayOperation)]
    [InlineData(EveryNumber)]
    [InlineData(EveryNullableOperation)]
    [InlineData(EveryTypeDeclaration)]
    [InlineData("static class Program { static int Main() { System.Console.Write(1); return 0; } }")]
    [InlineData("static class Program { static int D(int a, int b) { return a / b; } static int Main() { return D(4, 2); } }")]
    public void Linux_modules_call_only_glibc(string source)
    {
        string module = Emit(source, NativeTarget.LinuxX64);

        Assert.Subset(GlibcDeclarations, Declarations(module).ToHashSet());
        Assert.DoesNotMatch(@"@_(write|read|setmode)\b", module);
        AssertCallsOnlyWhatExists(module);
    }

    [Fact]
    public void Linux_modules_declare_only_what_the_program_uses()
    {
        Assert.Equal(
            ["declare ptr @calloc(i64, i64)", "declare void @free(ptr)", "declare void @_exit(i32)", "declare i64 @write(i32, ptr, i64)", "declare ptr @signal(i32, ptr)", "declare ptr @__errno_location()", "declare i32 @poll(ptr, i64, i32)", .. ThreadDeclarations, "declare i32 @mallopt(i32, i32)"],
            Declarations(Emit(EveryOwnerOperation, NativeTarget.LinuxX64)));
        Assert.Equal(
            ["declare void @_exit(i32)", "declare i64 @write(i32, ptr, i64)", "declare i64 @read(i32, ptr, i64)", "declare ptr @signal(i32, ptr)", "declare ptr @__errno_location()", "declare i32 @poll(ptr, i64, i32)", .. ThreadDeclarations],
            Declarations(Emit(EveryNumber, NativeTarget.LinuxX64)));
        Assert.Equal(MinimalDeclarations, Declarations(Emit(EveryOperation, NativeTarget.LinuxX64)));
    }

    /// <summary>
    /// As .NET does: a write to a closed pipe then fails and is ignored, instead of ending the program with SIGPIPE.
    /// Writing the message of a failure is also a write, and every Linux program can fail to start its thread.
    /// </summary>
    [Theory]
    [InlineData("static class Program { static int Main() { System.Console.Write(1); return 0; } }")]
    [InlineData("static class Program { static int D(int a, int b) { return a / b; } static int Main() { return D(4, 2); } }")]
    [InlineData("static class Program { static int Main() { return System.Console.Read(); } }")]
    [InlineData(Return42)]
    [InlineData(EveryOperation)]
    public void Linux_programs_ignore_broken_pipes_before_anything_else(string source)
    {
        string module = Emit(source, NativeTarget.LinuxX64);

        Assert.Contains("\ndefine i32 @main() #0 {\nentry:\n  call void @safesharp_ignore_broken_pipe()\n  %status = call i32 @safesharp_run_main_thread(", module);
        Assert.Equal(1, Regex.Count(module, "call void @safesharp_ignore_broken_pipe"));
        Assert.Contains("  %previous = call ptr @signal(i32 13, ptr inttoptr (i64 1 to ptr))\n", module);
        Assert.DoesNotContain("@_setmode", module);
    }

    /// <summary>
    /// A file or socket never gets the number of a closed standard output, not even for a moment in which another thread could
    /// write into it: the numbers are taken before any thread starts. Other programs need no such calls.
    /// </summary>
    [Fact]
    public void Linux_programs_reserve_the_standard_descriptors_before_they_open_anything()
    {
        const string Reserve = "  call void @safesharp_reserve_standard()\n  %status = call i32 @safesharp_run_main_thread(";
        Assert.Contains(Reserve, Emit("static class Program { static int Main() { using var file = SafeSharp.FileReader.Open(\"a\", out _); return 0; } }", NativeTarget.LinuxX64));
        Assert.Contains(Reserve, Emit("static class Program { static int Main() { using var listener = SafeSharp.Listener.Open(0, 1, out _); return 0; } }", NativeTarget.LinuxX64));
        Assert.Contains(Reserve, Emit("static class Program { static int Main() { using var c = SafeSharp.Connection.Open(\"127.0.0.1\", 1, 1, out _); return 0; } }", NativeTarget.LinuxX64));
        Assert.DoesNotContain("reserve_standard", Emit(Return42, NativeTarget.LinuxX64));
    }

    /// <summary>Every runtime function either exists for a target or is SS300; none falls back to the other target's.</summary>
    [Fact]
    public void Runtime_functions_fail_closed_on_the_other_target()
    {
        var linux = Assert.Throws<ToolchainException>(() => new LlvmRuntime(NativeTarget.LinuxX64).Use(LlvmRuntime.SetBinaryMode));
        Assert.Equal("the native runtime function 'set_binary_mode' is not implemented for x86_64-unknown-linux-gnu (ADR-0015)", linux.Message);
        var stack = Assert.Throws<ToolchainException>(() => new LlvmRuntime(NativeTarget.LinuxX64).Use(LlvmRuntime.KeepStackForOverflow));
        Assert.Equal("the native runtime function 'keep_stack_for_overflow' is not implemented for x86_64-unknown-linux-gnu (ADR-0015)", stack.Message);
        var windows = Assert.Throws<ToolchainException>(() => new LlvmRuntime(NativeTarget.WindowsX64).Use(LlvmRuntime.IgnoreBrokenPipe));
        Assert.Equal("the native runtime function 'ignore_broken_pipe' is not implemented for x86_64-pc-windows-msvc (ADR-0015)", windows.Message);
    }

    /// <summary>All of the Linux runtime at once, also functions that no program above needs.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Linux_runtime_is_complete_and_calls_only_glibc(bool hasThreads)
    {
        var runtime = new LlvmRuntime(NativeTarget.LinuxX64, hasThreads);
        foreach (string name in LlvmRuntime.Names(NativeTarget.LinuxX64))
        {
            runtime.Use(name);
        }

        var text = new System.Text.StringBuilder();
        runtime.Emit(text);
        string module = text.ToString();

        Assert.Equal(GlibcDeclarations.Order(StringComparer.Ordinal), Declarations(module).Order(StringComparer.Ordinal));
        Assert.DoesNotMatch(@"@_(write|read|setmode)\b", module);
        AssertCallsOnlyWhatExists(module);
    }

    /// <summary>What a Linux module may declare; LinuxRuntimeTests compares these with the C headers of the system.</summary>
    private static readonly HashSet<string> GlibcDeclarations =
    [
        "declare ptr @calloc(i64, i64)", "declare void @free(ptr)", "declare void @_exit(i32)",
        "declare i64 @write(i32, ptr, i64)", "declare i64 @read(i32, ptr, i64)", "declare ptr @signal(i32, ptr)",
        "declare ptr @__errno_location()", "declare i32 @poll(ptr, i64, i32)", "declare i32 @mallopt(i32, i32)", "declare i64 @getrandom(ptr, i64, i32)",
        "declare i32 @open(ptr, i32, ...)", "declare i32 @close(i32)", "declare i32 @flock(i32, i32)", "declare i32 @ftruncate(i32, i64)",
        "declare i32 @socket(i32, i32, i32)", "declare i32 @setsockopt(i32, i32, i32, ptr, i32)", "declare i32 @bind(i32, ptr, i32)", "declare i32 @listen(i32, i32)",
        "declare i32 @getsockname(i32, ptr, ptr)", "declare i32 @accept4(i32, ptr, ptr, i32)", "declare i32 @connect(i32, ptr, i32)", "declare i32 @shutdown(i32, i32)", "declare i64 @send(i32, ptr, i64, i32)", .. ThreadDeclarations,
        "declare i32 @pause()", "declare i64 @pthread_self()", "declare i32 @pthread_mutex_lock(ptr)", "declare i32 @pthread_mutex_unlock(ptr)",
        "declare i32 @pthread_cond_wait(ptr, ptr)", "declare i32 @pthread_cond_broadcast(ptr)",
        "declare i32 @clock_gettime(i32, ptr)", "declare i32 @sched_getaffinity(i32, i64, ptr)",
    ];

    private static IEnumerable<string> Declarations(string module) =>
        module.Split('\n').Where(l => l.StartsWith("declare", StringComparison.Ordinal));

    /// <summary>Every call goes to a function of the module, to a declared one, or to an intrinsic of LLVM.</summary>
    private static void AssertCallsOnlyWhatExists(string module)
    {
        var defined = Regex.Matches(module, @"^(?:define|declare) [^@]*(@[\w.]+)\(", RegexOptions.Multiline).Select(m => m.Groups[1].Value).ToHashSet();
        var called = Regex.Matches(module, @"\bcall [^@]*(@[\w.]+)\(").Select(m => m.Groups[1].Value).Where(f => !f.StartsWith("@llvm.", StringComparison.Ordinal)).ToHashSet();
        Assert.NotEmpty(called);
        Assert.Subset(defined, called);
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

        // The count of a string can be at any even address, so its accesses claim less than the default of an i64 (ADR-0027).
        module = Regex.Replace(module, @"(?<=(load i64, ptr %address|store i64 (1|%more|%less), ptr %address)), align 2(?=\n)", "");

        // An atomic access must say its alignment, and the count of a string and the seed have that of every object of the C heap.
        module = Regex.Replace(module, @"(?<=(load atomic i(32|64), ptr %address|store atomic i(32|64) (0|%thread), ptr %address) monotonic), align [48](?=\n)", ""); // The thread that has a lock.
        module = Regex.Replace(module, @"(?<=(load atomic i64, ptr (%address|@safesharp_seed) monotonic|atomicrmw (add|sub) ptr %address, i64 1 (monotonic|release))), align 8(?=\n)", "");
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
        Assert.Equal(2, Regex.Count(module, @"call void @safesharp_check_division_64\((i64 %r\d+), i64 (%r\d+), ptr @place\.\d+\)\n  %r\d+ = s(div|rem) \1, \2\n"));
        Assert.Equal(2, Regex.Count(module, " s(div|rem) i(32|64) "));
        Assert.Equal(3, Regex.Count(
            module, @"(%r\d+) = icmp eq i\d+ (%r\d+|7), 0\n  call void @safesharp_check_divisor\(i1 \1, ptr @place\.\d+\)\n  %r\d+ = u(div|rem) i\d+ %r\d+, \2\n"));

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
        Assert.Contains("i64 ptrtoint (ptr getelementptr (%\"Segment\", ptr null, i32 1) to i64), ptr @place.", module);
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
        Assert.Equal(2, Regex.Count(module, @"call void @safesharp_check_asserted\(ptr %r\d+, ptr @place\.\d+\)\n"));
        Assert.Matches(@"(%r\d+) = load ptr, ptr (%\w+)\n  call void @safesharp_check_proven\(ptr \1, ptr @place\.\d+\)\n  (%r\d+) = load ptr, ptr \2\n  %r\d+ = getelementptr %""Tree"", ptr \3, i32 0, i32 0\n", module);

        // Taking an owner out of a field leaves null there.
        Assert.Matches(@"(%r\d+) = getelementptr %""Tree"", ptr %r\d+, i32 0, i32 2\n  %r\d+ = load ptr, ptr \1\n  store ptr zeroinitializer, ptr \1\n", module);
    }

    [Fact]
    public void Declares_no_external_functions_but_the_stack_guarantee()
    {
        string module = Emit(EveryOperation);

        Assert.Equal([StackGuarantee], Declarations(module));
        Assert.Equal("define i32 @main()", Assert.Single(Regex.Matches(module, @"^define (?!internal).*\(\)", RegexOptions.Multiline)).Value);
    }

    [Fact]
    public void Declares_only_what_the_program_uses()
    {
        string module = Emit(EveryOwnerOperation);

        Assert.Equal(
            ["declare ptr @calloc(i64, i64)", "declare void @free(ptr)", "declare i32 @_write(i32, ptr, i32)", "declare void @_exit(i32)", StackGuarantee],
            module.Split('\n').Where(l => l.StartsWith("declare", StringComparison.Ordinal)));
        Assert.Equal(
            ["declare i32 @_write(i32, ptr, i32)", "declare i32 @_read(i32, ptr, i32)", "declare void @_exit(i32)", "declare i32 @_setmode(i32, i32)", StackGuarantee, .. WindowsErrorDeclarations],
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
        Assert.Equal(3, Regex.Count(module, @"(%r\d+) = call i64 @safesharp_check_index\(i32 %r\d+, i32 %r\d+, ptr @place\.\d+\)\n  %r\d+ = getelementptr i32, ptr %r\d+, i64 \1\n"));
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
        Assert.Equal(["keep_stack_for_overflow"], Regex.Matches(Emit(EveryOperation), @"@safesharp_(\w+)").Select(m => m.Groups[1].Value).Distinct());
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

        Assert.Contains("@text.0 = private constant { i64, [2 x i16] } { i64 0, [2 x i16] [i16 97, i16 98] }\n", module);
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

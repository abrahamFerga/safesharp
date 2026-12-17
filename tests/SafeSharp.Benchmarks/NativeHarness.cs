using System.Globalization;

namespace SafeSharp.Benchmarks;

/// <summary>
/// Adds a main function that calls the program repeatedly and prints one line per measured call, for native programs. The
/// program is called through a pointer that the optimizer cannot see through, so every call does all of its work.
/// </summary>
internal static class NativeHarness
{
    private const string LlvmTemplate = """

        declare i32 @QueryPerformanceCounter(ptr)
        declare i32 @QueryPerformanceFrequency(ptr)
        declare ptr @_ui64toa(i64, ptr, i32)
        declare i64 @strlen(ptr)

        @harness_program = internal global ptr @benchmark_program
        @harness_times = internal global [SAMPLES x i64] zeroinitializer
        @harness_newline = internal constant [1 x i8] c"\0A"
        @harness_allocated = global i64 0

        define internal void @harness_print(i64 %value) {
          %buffer = alloca [32 x i8]
          %text = call ptr @_ui64toa(i64 %value, ptr %buffer, i32 10)
          %length = call i64 @strlen(ptr %text)
          %length32 = trunc i64 %length to i32
          %written = call i32 @_write(i32 1, ptr %text, i32 %length32)
          %ended = call i32 @_write(i32 1, ptr @harness_newline, i32 1)
          ret void
        }

        define internal void @harness_call(ptr %time) {
        entry:
          %start_slot = alloca i64
          %end_slot = alloca i64
          %program = load volatile ptr, ptr @harness_program
          %started = call i32 @QueryPerformanceCounter(ptr %start_slot)
          %result = call i32 %program()
          %ended = call i32 @QueryPerformanceCounter(ptr %end_slot)
          %correct = icmp eq i32 %result, 42
          br i1 %correct, label %done, label %wrong
        wrong:
          call void @_exit(i32 1)
          unreachable
        done:
          %start = load i64, ptr %start_slot
          %end = load i64, ptr %end_slot
          %elapsed = sub i64 %end, %start
          store i64 %elapsed, ptr %time
          ret void
        }

        define i32 @main() {
        entry:
          %frequency_slot = alloca i64
          %queried = call i32 @QueryPerformanceFrequency(ptr %frequency_slot)
          br label %warmup
        warmup:
          %w = phi i32 [ 0, %entry ], [ %w_next, %warmup ]
          call void @harness_call(ptr @harness_times)
          %w_next = add i32 %w, 1
          %warm = icmp eq i32 %w_next, WARMUP
          br i1 %warm, label %measure, label %warmup
        measure:
          %m = phi i32 [ 0, %warmup ], [ %m_next, %measure ]
          %m_offset = zext i32 %m to i64
          %m_time = getelementptr i64, ptr @harness_times, i64 %m_offset
          call void @harness_call(ptr %m_time)
          %m_next = add i32 %m, 1
          %measured = icmp eq i32 %m_next, SAMPLES
          br i1 %measured, label %report, label %measure
        report:
          %frequency = load i64, ptr %frequency_slot
          call void @harness_print(i64 %frequency)
          %allocated = load volatile i64, ptr @harness_allocated
          call void @harness_print(i64 %allocated)
          br label %print
        print:
          %p = phi i32 [ 0, %report ], [ %p_next, %print ]
          %p_offset = zext i32 %p to i64
          %p_slot = getelementptr i64, ptr @harness_times, i64 %p_offset
          %time = load i64, ptr %p_slot
          call void @harness_print(i64 %time)
          %p_next = add i32 %p, 1
          %printed = icmp eq i32 %p_next, SAMPLES
          br i1 %printed, label %finished, label %print
        finished:
          ret i32 42
        }
        """;

    private const string CountedCalloc = """

        define internal ptr @counted_calloc(i64 %count, i64 %size) {
          %n = load i64, ptr @harness_allocated
          %next = add i64 %n, 1
          store i64 %next, ptr @harness_allocated
          %object = call ptr @calloc(i64 %count, i64 %size)
          ret ptr %object
        }

        """;

    private const string RustMain = "\nfn main() { std::process::exit(program()) }\n";

    private const string RustTemplate = """

        fn main() {
            let call = || {
                let program: fn() -> i32 = std::hint::black_box(program);
                let start = std::time::Instant::now();
                let result = program();
                let elapsed = start.elapsed().as_nanos();
                if result != 42 { std::process::exit(1); }
                elapsed
            };
            for _ in 0..WARMUP { call(); }
            let mut times = Vec::with_capacity(SAMPLES);
            for _ in 0..SAMPLES { times.push(call()); }
            println!("1000000000");
            println!("{}", allocated());
            for time in times { println!("{time}"); }
            std::process::exit(42);
        }

        """;

    private const string RustCounter = """
        static ALLOCATED: std::sync::atomic::AtomicU64 = std::sync::atomic::AtomicU64::new(0);
        struct Counter;
        unsafe impl std::alloc::GlobalAlloc for Counter {
            unsafe fn alloc(&self, layout: std::alloc::Layout) -> *mut u8 {
                ALLOCATED.fetch_add(1, std::sync::atomic::Ordering::Relaxed);
                unsafe { std::alloc::System.alloc(layout) }
            }
            unsafe fn dealloc(&self, pointer: *mut u8, layout: std::alloc::Layout) { unsafe { std::alloc::System.dealloc(pointer, layout) } }
        }
        #[global_allocator]
        static COUNTER: Counter = Counter;
        fn allocated() -> u64 { ALLOCATED.load(std::sync::atomic::Ordering::Relaxed) }

        """;

    public static string RustProgram(string source) => source + RustMain;

    public static string RustLoop(string source, int warmup, int samples, bool countsAllocations) =>
        source + Fill(RustTemplate, warmup, samples) + (countsAllocations ? RustCounter : "fn allocated() -> u64 { 0 }\n");

    public static string LlvmLoop(string module, int warmup, int samples)
    {
        const string Main = "define i32 @main()";
        if (module.Split(Main).Length != 2)
        {
            throw new InvalidOperationException("The module does not have one main function.");
        }

        string program = module.Replace(Main, "define internal i32 @benchmark_program()", StringComparison.Ordinal);
        // A program without owned memory does not declare the runtime.
        string[] needed = ["declare ptr @calloc(i64, i64)", "declare i32 @_write(i32, ptr, i32)", "declare void @_exit(i32)"];
        string declarations = string.Concat(needed.Where(d => !module.Contains(d, StringComparison.Ordinal)).Select(d => $"{d}\n"));
        return $"{program}\n{declarations}{Fill(LlvmTemplate, warmup, samples)}";
    }

    /// <summary>
    /// Takes the optimized loop, because LLVM may remove allocations, but not if their function is replaced before.
    /// </summary>
    public static string CountAllocations(string optimizedLoop)
    {
        if (!optimizedLoop.Contains(" @calloc(", StringComparison.Ordinal))
        {
            return optimizedLoop;
        }

        var lines = optimizedLoop.Split('\n').Select(line => line.StartsWith("declare ", StringComparison.Ordinal)
            ? line
            : line.Replace(" @calloc(", " @counted_calloc(", StringComparison.Ordinal));
        return string.Join('\n', lines) + CountedCalloc;
    }

    private static string Fill(string template, int warmup, int samples) => template
        .Replace("WARMUP", warmup.ToString(CultureInfo.InvariantCulture), StringComparison.Ordinal)
        .Replace("SAMPLES", samples.ToString(CultureInfo.InvariantCulture), StringComparison.Ordinal);
}

using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using SafeSharp.Backend.LLVM;

namespace SafeSharp.IntegrationTests;

/// <summary>
/// The checked heap on Linux, on modules written by hand in the form that the compiler emits: they declare calloc, free
/// and write as in ADR-0015's table "Runtime on glibc". The tests mirror what <see cref="CheckedHeapTests"/> checks on
/// Windows with compiled programs, and add the failures of the system that the Linux heap reports itself.
/// </summary>
public class CheckedHeapLinuxTests
{
    private const int OutOfMemory = 12; // ENOMEM
    private const int BadFile = 9; // EBADF

    public static TheoryData<OptimizationLevel> Levels => [OptimizationLevel.O0, OptimizationLevel.O3];

    /// <summary>
    /// The SHA-256 of two modules instrumented by the code before the Linux heap (commit 0de5afe), computed from its source
    /// by an independent script. The Windows module must not change.
    /// </summary>
    [Theory]
    [InlineData(false, "379f0fcdccc06b4dd18bd49d56ead08491838e75ac44ceef3f9531fb46a96290")]
    [InlineData(true, "4b839a9caad202ea29c96253c3d4859fdc7bfc43d0a08f5db1569f4399095a31")]
    public void The_Windows_module_is_unchanged(bool writes, string expected)
    {
        string module = writes ? WindowsSampleWithOutput : WindowsSample;

        string instrumented = CheckedHeap.Instrument(module, NativeTarget.WindowsX64);

        Assert.Equal(expected, Convert.ToHexStringLower(SHA256.HashData(Encoding.ASCII.GetBytes(instrumented))));
    }

    [Theory]
    [MemberData(nameof(Levels))]
    public void Objects_are_zero_and_end_at_the_end_of_a_page(OptimizationLevel level)
    {
        long[] sizes = [0, 1, 5, 16, 4079, 4080, 4081, 4096, 100_000];
        var body = new StringBuilder();
        for (int i = 0; i < sizes.Length; i++)
        {
            body.Append(CultureInfo.InvariantCulture, $"""
                  %result{i} = call i32 @check(i64 {sizes[i]})
                  %bad{i} = icmp ne i32 %result{i}, 0
                  br i1 %bad{i}, label %failed{i}, label %checked{i}
                failed{i}:
                  %status{i} = add i32 %result{i}, {10 * (i + 1)}
                  ret i32 %status{i}
                checked{i}:

                """);
        }

        body.Append("""
              call void @free(ptr null)
              %written = call i64 @write(i32 1, ptr @ok, i64 2)
              ret i32 42
            """);

        var run = CheckedHeap.RunModule(Module(body.ToString(), Check + "\n@ok = internal constant [2 x i8] c\"ok\"\n"), level);

        Assert.Equal((42, "ok", "", (long?)sizes.Length, (long?)sizes.Length), Describe(run));
    }

    [Theory]
    [MemberData(nameof(Levels))]
    public void A_leak_is_counted(OptimizationLevel level)
    {
        var run = CheckedHeap.RunModule(
            Module("""
                  %kept = call ptr @calloc(i64 1, i64 8)
                  %freed = call ptr @calloc(i64 1, i64 8)
                  call void @free(ptr %freed)
                  ret i32 7
                """),
            level);

        Assert.Equal((7, "", "", 2L, 1L), Describe(run));
    }

    /// <summary>The counters follow the program's own output, after the marker, with every digit.</summary>
    [Theory]
    [InlineData(OptimizationLevel.O0, 0)]
    [InlineData(OptimizationLevel.O3, 0)]
    [InlineData(OptimizationLevel.O0, 123_456)]
    [InlineData(OptimizationLevel.O3, 123_456)]
    public void The_counters_follow_the_marker(OptimizationLevel level, int count)
    {
        string module = Module($"""
              %written = call i64 @write(i32 1, ptr @ok, i64 2)
              br label %loop
            loop:
              %i = phi i32 [ 0, %entry ], [ %next, %body ]
              %done = icmp eq i32 %i, {count}
              br i1 %done, label %end, label %body
            body:
              %object = call ptr @calloc(i64 1, i64 24)
              store volatile i32 %i, ptr %object
              call void @free(ptr %object)
              %next = add i32 %i, 1
              br label %loop
            end:
              ret i32 3
            """,
            "@ok = internal constant [2 x i8] c\"ok\"\n");

        var process = CheckedHeap.Execute(CheckedHeap.Instrument(module), level);

        Assert.Equal((3, $"ok\u0001{count}/{count}", ""), (process.ExitCode, process.StandardOutput, process.StandardError));
        Assert.Equal((3, "ok", "", (long?)count, (long?)count), Describe(CheckedHeap.Judge(process)));
    }

    /// <summary>
    /// SIGSEGV is the only sign of a detected error, and it also has other causes. The control, the same access before
    /// the free, shows that the access itself is valid.
    /// </summary>
    [Theory]
    [MemberData(nameof(Levels))]
    public void An_access_after_the_free_crashes(OptimizationLevel level)
    {
        Assert.Equal(
            (41, "", "", 1L, 1L),
            Describe(CheckedHeap.RunModule(Module("""
                  %object = call ptr @calloc(i64 1, i64 4)
                  store volatile i32 41, ptr %object
                  %value = load volatile i32, ptr %object
                  call void @free(ptr %object)
                  ret i32 %value
                """), level)));

        AssertCrashes(
            """
              %object = call ptr @calloc(i64 1, i64 4)
              store volatile i32 41, ptr %object
              call void @free(ptr %object)
              %value = load volatile i32, ptr %object
              ret i32 %value
            """,
            level);
    }

    /// <summary>The control frees the object once.</summary>
    [Theory]
    [MemberData(nameof(Levels))]
    public void A_double_free_crashes(OptimizationLevel level)
    {
        Assert.Equal(
            (0, "", "", 1L, 1L),
            Describe(CheckedHeap.RunModule(Module("""
                  %object = call ptr @calloc(i64 1, i64 4)
                  call void @free(ptr %object)
                  ret i32 0
                """), level)));

        AssertCrashes(
            """
              %object = call ptr @calloc(i64 1, i64 4)
              call void @free(ptr %object)
              call void @free(ptr %object)
              ret i32 0
            """,
            level);
    }

    /// <summary>
    /// The pages of a freed object are never given out again, also not to the next object of the same size, so an access
    /// through the old pointer crashes instead of reading the new object.
    /// </summary>
    [Theory]
    [MemberData(nameof(Levels))]
    public void Freed_pages_are_not_given_out_again(OptimizationLevel level) =>
        AssertCrashes(
            """
              %old = call ptr @calloc(i64 1, i64 8)
              store volatile i64 1, ptr %old
              call void @free(ptr %old)
              %new = call ptr @calloc(i64 1, i64 8)
              store volatile i64 2, ptr %new
              %value = load volatile i64, ptr %old
              call void @free(ptr %new)
              %status = trunc i64 %value to i32
              ret i32 %status
            """,
            level);

    /// <summary>
    /// The pages of a freed object are given back to the system: mincore reports the page as not resident, although both
    /// of its ends were written.
    /// </summary>
    [Theory]
    [MemberData(nameof(Levels))]
    public void Freed_pages_are_released(OptimizationLevel level)
    {
        string module = Module("""
              %vector = alloca [1 x i8]
              %object = call ptr @calloc(i64 1, i64 4096)
              store volatile i8 1, ptr %object
              %last = getelementptr i8, ptr %object, i64 4095
              store volatile i8 1, ptr %last
              call void @free(ptr %object)
              %queried = call i32 @mincore(ptr %object, i64 4096, ptr %vector)
              %failed = icmp ne i32 %queried, 0
              br i1 %failed, label %error, label %look
            error:
              ret i32 50
            look:
              %flags = load i8, ptr %vector
              %resident = and i8 %flags, 1
              %status = zext i8 %resident to i32
              ret i32 %status
            """).Replace("declare i64 @write(i32, ptr, i64)\n", "declare i64 @write(i32, ptr, i64)\ndeclare i32 @mincore(ptr, i64, ptr)\n", StringComparison.Ordinal);

        Assert.Equal((0, "", "", 1L, 1L), Describe(CheckedHeap.RunModule(module, level)));
    }

    /// <summary>Just past the end of a one-byte object, and far behind it, where an unchecked index of an array could reach.</summary>
    [Theory]
    [InlineData(OptimizationLevel.O0, 1)]
    [InlineData(OptimizationLevel.O0, 2)]
    [InlineData(OptimizationLevel.O0, 3)]
    [InlineData(OptimizationLevel.O0, 8_000_000)]
    [InlineData(OptimizationLevel.O3, 1)]
    [InlineData(OptimizationLevel.O3, 2)]
    [InlineData(OptimizationLevel.O3, 3)]
    [InlineData(OptimizationLevel.O3, 8_000_000)]
    public void An_access_past_the_end_crashes(OptimizationLevel level, int offset)
    {
        string body = $"""
              %object = call ptr @calloc(i64 1, i64 1)
              %place = getelementptr i8, ptr %object, i64 {offset}
              store volatile i8 1, ptr %place
              call void @free(ptr %object)
              ret i32 9
            """;
        var run = CheckedHeap.RunModule(Module(body.Replace($"ptr %object, i64 {offset}", "ptr %object, i64 0", StringComparison.Ordinal)), level);
        Assert.Equal((9, "", "", 1L, 1L), Describe(run));

        AssertCrashes(body, level);
    }

    /// <summary>
    /// The same while the next object is live, so its pages are mapped: only the guard page behind the first object
    /// separates the two. Without it, the write would land in the second object's pages and go unnoticed.
    /// </summary>
    [Theory]
    [InlineData(OptimizationLevel.O0, 1)]
    [InlineData(OptimizationLevel.O0, 4096)]
    [InlineData(OptimizationLevel.O3, 1)]
    [InlineData(OptimizationLevel.O3, 4096)]
    public void An_access_past_the_end_crashes_while_the_next_object_is_live(OptimizationLevel level, int offset)
    {
        string body = $"""
              %first = call ptr @calloc(i64 1, i64 1)
              %second = call ptr @calloc(i64 1, i64 1)
              store volatile i8 1, ptr %second
              %place = getelementptr i8, ptr %first, i64 {offset}
              store volatile i8 1, ptr %place
              call void @free(ptr %second)
              call void @free(ptr %first)
              ret i32 9
            """;
        var run = CheckedHeap.RunModule(Module(body.Replace($"ptr %first, i64 {offset}", "ptr %first, i64 0", StringComparison.Ordinal)), level);
        Assert.Equal((9, "", "", 2L, 2L), Describe(run));

        AssertCrashes(body, level);
    }

    [Theory]
    [MemberData(nameof(Levels))]
    public void Too_many_objects_are_refused(OptimizationLevel level)
    {
        string module = Module("""
              br label %loop
            loop:
              %i = phi i32 [ 0, %entry ], [ %next, %loop ]
              %object = call ptr @calloc(i64 1, i64 4)
              call void @free(ptr %object)
              %next = add i32 %i, 1
              %done = icmp eq i32 %next, 200001
              br i1 %done, label %end, label %loop
            end:
              ret i32 0
            """);

        var refused = Assert.ThrowsAny<Xunit.Sdk.XunitException>(() => CheckedHeap.RunModule(module, level));

        Assert.Contains("too much for the checked heap", refused.Message, StringComparison.Ordinal);
    }

    /// <summary>
    /// Freed objects give their mappings back. Without MAP_NORESERVE, the kernel would account the pages of each object and
    /// never merge them with the reservation again, and the program would end after about vm.max_map_count / 2 objects.
    /// </summary>
    [Theory]
    [MemberData(nameof(Levels))]
    public void Freed_objects_do_not_count_against_the_map_count(OptimizationLevel level)
    {
        RequireNoReserve();
        int objects = 199_999;
        Assert.SkipUnless(MaxMapCount() / 2 < objects, $"vm.max_map_count is {MaxMapCount()}: the test needs more objects than can be live at once");

        var run = CheckedHeap.RunModule(
            Module($"""
                  br label %loop
                loop:
                  %i = phi i32 [ 0, %entry ], [ %next, %loop ]
                  %object = call ptr @calloc(i64 1, i64 4096)
                  %last = getelementptr i8, ptr %object, i64 4095
                  store volatile i8 1, ptr %last
                  call void @free(ptr %object)
                  %next = add i32 %i, 1
                  %done = icmp eq i32 %next, {objects}
                  br i1 %done, label %end, label %loop
                end:
                  ret i32 0
                """),
            level);

        Assert.Equal((0, "", "", (long?)objects, (long?)objects), Describe(run));
    }

    /// <summary>
    /// Rounds of live objects that each fit under vm.max_map_count, freed in an order that splits the mappings. Objects that
    /// were written while untouched pages surrounded them get an anon_vma of their own unless the heap gave the region one at
    /// the start; their mappings then never merge again, and a later round fails.
    /// </summary>
    [Theory]
    [MemberData(nameof(Levels))]
    public void Live_objects_give_their_mappings_back(OptimizationLevel level)
    {
        RequireNoReserve();
        int objects = MaxMapCount() * 2 / 5;
        Assert.SkipWhen(3 * objects >= 200_000, $"vm.max_map_count is {MaxMapCount()}: the rounds need more objects than the checked heap allows");

        var run = CheckedHeap.RunModule(
            Module(
                "  call void @round()\n  call void @round()\n  call void @round()\n  ret i32 0\n",
                $$"""
                @objects = internal global [{{objects}} x ptr] zeroinitializer

                define internal void @round() #0 {
                entry:
                  br label %allocate
                allocate:
                  %i = phi i64 [ 0, %entry ], [ %next, %allocate ]
                  %object = call ptr @calloc(i64 1, i64 8)
                  store volatile i64 1, ptr %object
                  %slot = getelementptr ptr, ptr @objects, i64 %i
                  store ptr %object, ptr %slot
                  %next = add i64 %i, 1
                  %allocated = icmp eq i64 %next, {{objects}}
                  br i1 %allocated, label %even, label %allocate
                even:
                  %j = phi i64 [ 0, %allocate ], [ %next_j, %even ]
                  %slot_j = getelementptr ptr, ptr @objects, i64 %j
                  %object_j = load ptr, ptr %slot_j
                  call void @free(ptr %object_j)
                  %next_j = add i64 %j, 2
                  %even_freed = icmp uge i64 %next_j, {{objects}}
                  br i1 %even_freed, label %odd, label %even
                odd:
                  %k = phi i64 [ 1, %even ], [ %next_k, %odd ]
                  %slot_k = getelementptr ptr, ptr @objects, i64 %k
                  %object_k = load ptr, ptr %slot_k
                  call void @free(ptr %object_k)
                  %next_k = add i64 %k, 2
                  %odd_freed = icmp uge i64 %next_k, {{objects}}
                  br i1 %odd_freed, label %end, label %odd
                end:
                  ret void
                }

                """),
            level);

        Assert.Equal((0, "", "", (long?)(3 * objects), (long?)(3 * objects)), Describe(run));
    }

    /// <summary>Each live object needs two mappings, its pages and the guard page behind them.</summary>
    [Theory]
    [MemberData(nameof(Levels))]
    public void Too_many_live_objects_for_the_map_count_are_a_failure_of_the_environment(OptimizationLevel level)
    {
        HostTarget.RequireLinux("vm.max_map_count of Linux");
        int objects = (MaxMapCount() / 2) + 1000;
        Assert.SkipWhen(objects >= 200_000, $"vm.max_map_count is {MaxMapCount()}: more live objects than the checked heap allows");

        var result = CheckedHeap.Execute(
            CheckedHeap.Instrument(Module($"""
                  br label %loop
                loop:
                  %i = phi i32 [ 0, %entry ], [ %next, %loop ]
                  %object = call ptr @calloc(i64 1, i64 4)
                  %next = add i32 %i, 1
                  %done = icmp eq i32 %next, {objects}
                  br i1 %done, label %end, label %loop
                end:
                  ret i32 0
                """)),
            level);

        AssertEnvironmentFailure(result, $"mprotect failed, errno {OutOfMemory}");
    }

    /// <summary>Under a small RLIMIT_AS, mmap cannot reserve the region of 1 TiB.</summary>
    [Theory]
    [MemberData(nameof(Levels))]
    public void A_failing_mmap_is_a_failure_of_the_environment(OptimizationLevel level)
    {
        var result = ExecuteLimited(Module("  ret i32 0\n"), level, "ulimit -v 1048576");

        AssertEnvironmentFailure(result, $"mmap failed, errno {OutOfMemory}");
    }

    /// <summary>Under a small RLIMIT_DATA, mprotect cannot make a large object writable; reserving the region still works.</summary>
    [Theory]
    [MemberData(nameof(Levels))]
    public void A_failing_mprotect_is_a_failure_of_the_environment(OptimizationLevel level)
    {
        string module = Module("""
              %small = call ptr @calloc(i64 1, i64 4096)
              call void @free(ptr %small)
              %written = call i64 @write(i32 1, ptr @ok, i64 2)
              %large = call ptr @calloc(i64 1, i64 268435456)
              ret i32 0
            """,
            "@ok = internal constant [2 x i8] c\"ok\"\n");

        var result = ExecuteLimited(module, level, "ulimit -d 65536");

        AssertEnvironmentFailure(result, $"mprotect failed, errno {OutOfMemory}", "ok");
    }

    [Theory]
    [MemberData(nameof(Levels))]
    public void A_failing_write_of_the_counters_is_a_failure_of_the_environment(OptimizationLevel level)
    {
        var result = ExecuteLimited(Module("  ret i32 0\n"), level, "exec >&-");

        AssertEnvironmentFailure(result, $"write failed, errno {BadFile}");
    }

    /// <summary>The size is checked before any arithmetic on addresses, also when count times size overflows.</summary>
    [Theory]
    [InlineData(OptimizationLevel.O0, 1L << 33, 1L << 33)]
    [InlineData(OptimizationLevel.O3, 1L << 33, 1L << 33)]
    [InlineData(OptimizationLevel.O0, 1, (1L << 40) + 1)]
    [InlineData(OptimizationLevel.O3, 1, (1L << 40) + 1)]
    [InlineData(OptimizationLevel.O0, 1, -1)]
    [InlineData(OptimizationLevel.O3, 1, -1)]
    public void An_object_larger_than_the_region_is_a_failure_of_the_environment(OptimizationLevel level, long count, long size)
    {
        var result = CheckedHeap.Execute(
            CheckedHeap.Instrument(Module($"""
                  %object = call ptr @calloc(i64 {count}, i64 {size})
                  ret i32 0
                """)),
            level);

        AssertEnvironmentFailure(result, "an object does not fit into the region");
    }

    /// <summary>
    /// The region of 1 TiB holds one object of its size less the page at its start, a guard page and a header, and nothing
    /// after it. One byte more does not fit.
    /// </summary>
    [Theory]
    [InlineData(OptimizationLevel.O0, 0)]
    [InlineData(OptimizationLevel.O3, 0)]
    [InlineData(OptimizationLevel.O0, 1)]
    [InlineData(OptimizationLevel.O3, 1)]
    public void The_region_ends_after_the_last_object_that_fits(OptimizationLevel level, int more)
    {
        RequireNoReserve();
        string module = Module($"""
              %object = call ptr @calloc(i64 1, i64 {(1L << 40) - 4096 - 4096 - 16 + more})
              store volatile i8 1, ptr %object
              call void @free(ptr %object)
              %written = call i64 @write(i32 1, ptr @ok, i64 2)
              %next = call ptr @calloc(i64 1, i64 0)
              ret i32 0
            """,
            "@ok = internal constant [2 x i8] c\"ok\"\n");

        var result = CheckedHeap.Execute(CheckedHeap.Instrument(module), level);

        AssertEnvironmentFailure(result, "an object does not fit into the region", more == 0 ? "ok" : "");
    }

    /// <summary>
    /// A free trusts no header that cannot belong to an object of the heap: not one of zeros in front of a global, nor the
    /// first bytes of an object in front of an address inside it.
    /// </summary>
    [Theory]
    [InlineData(OptimizationLevel.O0, "getelementptr i8, ptr @global, i64 16")]
    [InlineData(OptimizationLevel.O3, "getelementptr i8, ptr @global, i64 16")]
    [InlineData(OptimizationLevel.O0, "getelementptr i8, ptr %object, i64 16")]
    [InlineData(OptimizationLevel.O3, "getelementptr i8, ptr %object, i64 16")]
    public void A_free_of_an_address_that_the_heap_did_not_allocate_is_detected(OptimizationLevel level, string address)
    {
        string module = Module(
            $"""
              %object = call ptr @calloc(i64 1, i64 64)
              %address = {address}
              call void @free(ptr %address)
              ret i32 0
            """,
            "@global = internal global [32 x i8] zeroinitializer\n");

        var result = CheckedHeap.Execute(CheckedHeap.Instrument(module), level);

        Assert.Equal(
            (CheckedHeap.InvalidFree, "", $"{CheckedHeap.FailurePrefix}free of an address that the heap did not allocate\n"),
            (result.ExitCode, result.StandardOutput, result.StandardError));
        var reported = Assert.ThrowsAny<Xunit.Sdk.XunitException>(() => CheckedHeap.Judge(result));
        Assert.Contains("freed an address that the checked heap did not allocate", reported.Message, StringComparison.Ordinal);
    }

    /// <summary>
    /// A header forged inside a live object of 8,192 bytes, in front of an address inside it. The object's pages run from
    /// its base to base + 12,288, the object starts at base + 4,096, and the next free place is base + 16,384. Each case
    /// breaks exactly one condition of the free, in the order of the code: a base that is not at the start of a page, a
    /// size that is not whole pages, a base in front of the region's first object, pages beyond the next free place, an
    /// address inside its own header, and an address behind the pages.
    /// </summary>
    [Theory]
    [InlineData(OptimizationLevel.O0, 8, "%real_size", 32)]
    [InlineData(OptimizationLevel.O3, 8, "%real_size", 32)]
    [InlineData(OptimizationLevel.O0, 0, "12296", 32)]
    [InlineData(OptimizationLevel.O3, 0, "12296", 32)]
    [InlineData(OptimizationLevel.O0, -4096, "16384", 32)]
    [InlineData(OptimizationLevel.O3, -4096, "16384", 32)]
    [InlineData(OptimizationLevel.O0, 0, "20480", 32)]
    [InlineData(OptimizationLevel.O3, 0, "20480", 32)]
    [InlineData(OptimizationLevel.O0, 8192, "4096", 4104)]
    [InlineData(OptimizationLevel.O3, 8192, "4096", 4104)]
    [InlineData(OptimizationLevel.O0, 0, "4096", 32)]
    [InlineData(OptimizationLevel.O3, 0, "4096", 32)]
    public void A_free_after_a_forged_header_is_detected(OptimizationLevel level, int baseOffset, string size, int distance)
    {
        string module = Module($"""
              %object = call ptr @calloc(i64 1, i64 8192)
              %base_slot = getelementptr i8, ptr %object, i64 -16
              %real_base = load ptr, ptr %base_slot, align 1
              %size_slot = getelementptr i8, ptr %object, i64 -8
              %real_size = load i64, ptr %size_slot, align 1
              %forged_base = getelementptr i8, ptr %real_base, i64 {baseOffset}
              %forged_size = add i64 {size}, 0
              %address = getelementptr i8, ptr %object, i64 {distance}
              %header = getelementptr i8, ptr %address, i64 -16
              store ptr %forged_base, ptr %header, align 1
              %forged_size_slot = getelementptr i8, ptr %address, i64 -8
              store i64 %forged_size, ptr %forged_size_slot, align 1
              call void @free(ptr %address)
              ret i32 0
            """);

        AssertInvalidFree(CheckedHeap.Execute(CheckedHeap.Instrument(module), level));
    }

    /// <summary>A header forged on the stack, which is above the region: its base is behind the next free place.</summary>
    [Theory]
    [MemberData(nameof(Levels))]
    public void A_free_after_a_header_behind_the_next_free_place_is_detected(OptimizationLevel level)
    {
        string module = Module("""
              %frame = alloca [32 x i8], align 16
              %object = call ptr @calloc(i64 1, i64 8192)
              %base_slot = getelementptr i8, ptr %object, i64 -16
              %real_base = load ptr, ptr %base_slot, align 1
              %address = getelementptr i8, ptr %frame, i64 16
              %forged_base = getelementptr i8, ptr %real_base, i64 20480
              %address_value = ptrtoint ptr %address to i64
              %base_value = ptrtoint ptr %forged_base to i64
              %distance = sub i64 %address_value, %base_value
              %rounded = add i64 %distance, 4095
              %forged_size = and i64 %rounded, -4096
              store volatile ptr %forged_base, ptr %frame, align 1
              %forged_size_slot = getelementptr i8, ptr %frame, i64 8
              store volatile i64 %forged_size, ptr %forged_size_slot, align 1
              call void @free(ptr %address)
              ret i32 0
            """);

        AssertInvalidFree(CheckedHeap.Execute(CheckedHeap.Instrument(module), level));
    }

    private static void AssertInvalidFree(ProcessResult result) =>
        Assert.Equal(
            (CheckedHeap.InvalidFree, "", $"{CheckedHeap.FailurePrefix}free of an address that the heap did not allocate\n"),
            (result.ExitCode, result.StandardOutput, result.StandardError));

    /// <summary>The module of the compiler declares what the heap needs; the heap must not declare it a second time.</summary>
    [Fact]
    public void The_heap_uses_the_declarations_of_the_module()
    {
        string module = Module("  %error = call ptr @__errno_location()\n  call void @_exit(i32 5)\n  ret i32 0\n").Replace(
            "declare i64 @write(i32, ptr, i64)\n",
            "declare i64 @write(i32, ptr, i64)\ndeclare void @_exit(i32)\ndeclare ptr @__errno_location()\n",
            StringComparison.Ordinal);

        string instrumented = CheckedHeap.Instrument(module);

        Assert.Equal(
            (1, 1, 1, 1),
            (Count(instrumented, "declare i64 @write("), Count(instrumented, "declare void @_exit("),
                Count(instrumented, "declare ptr @__errno_location("), Count(instrumented, "declare ptr @mmap(")));
        Assert.Equal((5, "", ""), (CheckedHeap.Execute(instrumented, OptimizationLevel.O0) is var p ? (p.ExitCode, p.StandardOutput, p.StandardError) : default));

        var conflict = Assert.ThrowsAny<Xunit.Sdk.XunitException>(
            () => CheckedHeap.Instrument(module.Replace("declare void @_exit(i32)\n", "declare void @_exit(i64)\n", StringComparison.Ordinal)));
        Assert.Contains("uses @_exit( but not as 'declare void @_exit(i32)'", conflict.Message, StringComparison.Ordinal);

        static int Count(string text, string part) => text.Split(part).Length - 1;
    }

    private static void AssertCrashes(string body, OptimizationLevel level)
    {
        HostTarget.RequireLinux("SIGSEGV of the Linux heap");
        var run = CheckedHeap.RunModule(Module(body), level);

        Assert.Equal((HostTarget.InvalidAccess, "", "", (long?)null), (run.Process.ExitCode, run.Process.StandardOutput, run.Process.StandardError, run.Allocated));
    }

    private static void AssertEnvironmentFailure(ProcessResult result, string message, string output = "")
    {
        Assert.Equal(
            (CheckedHeap.EnvironmentFailure, output, $"{CheckedHeap.FailurePrefix}{message}\n"),
            (result.ExitCode, result.StandardOutput, result.StandardError));
        Assert.True(CheckedHeap.IsEnvironmentFailure(result));
        var reported = Assert.ThrowsAny<Xunit.Sdk.XunitException>(() => CheckedHeap.Judge(result));
        Assert.Contains("failure of the test environment", reported.Message, StringComparison.Ordinal);
    }

    /// <summary>
    /// Runs the instrumented module through /bin/sh, which first runs the given command, such as a ulimit, and then
    /// becomes the program. The launcher of <see cref="NativeProgram.Run"/> starts the shell and reports how it ended.
    /// </summary>
    private static ProcessResult ExecuteLimited(string module, OptimizationLevel level, string command)
    {
        HostTarget.RequireLinux("limits of a Linux shell");
        using var directory = new TempDirectory();
        string executable = directory.PathOf("program");
        CheckedHeap.Build(CheckedHeap.Instrument(module), level, executable);
        return NativeProgram.RequireFinished(
            executable,
            NativeProgram.Run("/bin/sh", ["-c", $"{command} && exec \"$0\"", executable], NativeProgram.TimeLimit));
    }

    /// <summary>
    /// The kernel ignores MAP_NORESERVE when vm.overcommit_memory is 2. It then accounts every object, its mappings no longer
    /// merge, and a region of 1 TiB cannot be writable. The heap still fails closed there, with its own status.
    /// </summary>
    private static void RequireNoReserve()
    {
        HostTarget.RequireLinux("MAP_NORESERVE of Linux");
        string overcommit = File.ReadAllText("/proc/sys/vm/overcommit_memory").Trim();
        Assert.SkipWhen(overcommit == "2", "vm.overcommit_memory is 2, so the kernel ignores MAP_NORESERVE");
    }

    private static int MaxMapCount() =>
        int.Parse(File.ReadAllText("/proc/sys/vm/max_map_count").Trim(), CultureInfo.InvariantCulture);

    private static (int ExitCode, string Output, string Error, long? Allocated, long? Freed) Describe(CheckedRun run) =>
        (run.Process.ExitCode, run.Process.StandardOutput, run.Process.StandardError, run.Allocated, run.Freed);

    /// <summary>
    /// A module in the form of the compiler's Linux modules: its body is the code of main after its first label, entry.
    /// Every function has the stack probes.
    /// </summary>
    private static string Module(string body, string globals = "")
    {
        HostTarget.RequireLinux("the heap on mmap");
        return $"""
            source_filename = "hand-written.ll"
            target datalayout = "{NativeTarget.LinuxX64.DataLayout}"
            target triple = "{NativeTarget.LinuxX64.Triple}"

            declare ptr @calloc(i64, i64)
            declare void @free(ptr)
            declare i64 @write(i32, ptr, i64)

            """ + globals + "\ndefine i32 @main() #0 {\nentry:\n" + body + "\n}\n\nattributes #0 = { \"probe-stack\"=\"inline-asm\" }\n";
    }

    /// <summary>
    /// Allocates an object of the given size and returns 0 if it is zero and ends at the end of a page; then writes its first
    /// and last byte and frees it. Otherwise 1 for the place and 2 for a byte that is not zero.
    /// </summary>
    private const string Check = """
        define internal i32 @check(i64 %size) #0 {
        entry:
          %object = call ptr @calloc(i64 1, i64 %size)
          %end = getelementptr i8, ptr %object, i64 %size
          %end_address = ptrtoint ptr %end to i64
          %offset = and i64 %end_address, 4095
          %aligned = icmp eq i64 %offset, 0
          br i1 %aligned, label %loop, label %misplaced
        misplaced:
          ret i32 1
        loop:
          %i = phi i64 [ 0, %entry ], [ %next, %zero ]
          %done = icmp eq i64 %i, %size
          br i1 %done, label %use, label %byte
        byte:
          %place = getelementptr i8, ptr %object, i64 %i
          %value = load volatile i8, ptr %place
          %is_zero = icmp eq i8 %value, 0
          br i1 %is_zero, label %zero, label %dirty
        zero:
          %next = add i64 %i, 1
          br label %loop
        dirty:
          ret i32 2
        use:
          %empty = icmp eq i64 %size, 0
          br i1 %empty, label %free, label %write
        write:
          store volatile i8 1, ptr %object
          %last = getelementptr i8, ptr %end, i64 -1
          store volatile i8 1, ptr %last
          br label %free
        free:
          call void @free(ptr %object)
          ret i32 0
        }
        """;

    private const string WindowsSample = """
        source_filename = "sample.cs"
        target datalayout = "e-m:w-p270:32:32-p271:32:32-p272:64:64-i64:64-i128:128-f80:128-n8:16:32:64-S128"
        target triple = "x86_64-pc-windows-msvc"

        declare ptr @calloc(i64, i64)
        declare void @free(ptr)

        define i32 @main() {
        entry:
          %object = call ptr @calloc(i64 1, i64 4)
          store i32 42, ptr %object
          %value = load i32, ptr %object
          call void @free(ptr %object)
          ret i32 %value
        }

        """;

    private const string WindowsSampleWithOutput = """
        source_filename = "sample.cs"
        target datalayout = "e-m:w-p270:32:32-p271:32:32-p272:64:64-i64:64-i128:128-f80:128-n8:16:32:64-S128"
        target triple = "x86_64-pc-windows-msvc"

        @text = internal constant [2 x i8] c"ok"

        declare ptr @calloc(i64, i64)
        declare void @free(ptr)
        declare i32 @_write(i32, ptr, i32)

        define i32 @main() {
        entry:
          %written = call i32 @_write(i32 1, ptr @text, i32 2)
          %object = call ptr @calloc(i64 1, i64 4)
          call void @free(ptr %object)
          ret i32 0
        }

        """;
}

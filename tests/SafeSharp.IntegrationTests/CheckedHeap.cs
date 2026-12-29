using System.Globalization;
using SafeSharp.Backend.LLVM;

namespace SafeSharp.IntegrationTests;

/// <param name="Allocated">Number of objects allocated, or null if the program did not reach its end.</param>
/// <param name="Process">Its standard output is only what the program itself wrote.</param>
/// <param name="Live">
/// The number of objects that were allocated and not freed at each <see cref="CheckedHeap.CountMarker"/> of the program, if
/// it was asked for.
/// </param>
internal sealed record CheckedRun(ProcessResult Process, long? Allocated, long? Freed, IReadOnlyList<int> Live);

/// <summary>
/// Runs a module produced by the compiler with a diagnostic allocator in place of the C runtime heap. Every object gets
/// its own pages, ends at the last committed byte, and its pages are decommitted when it is freed. An access after the
/// free, a second free or an access past the end therefore crashes the process. An access in front of an object crashes
/// only where it reaches memory without access. The object's pages in front of it, up to almost a page, and its header
/// can be written; before them, the page after the previous object catches one page, and further in front the pages of
/// the previous object can be written while it is live. In front of the first object lies, on Linux, the first page of
/// the region, which has no access, and on Windows whatever precedes the region. Like free of C, the function ignores
/// null; a missing free is still noticed, by the counters. Address space is never reused. Fresh pages are always zero,
/// so missing zero initialization must be tested on the normal heap. At exit the program prints how many objects were
/// allocated and freed.
/// <para>
/// All pages are in one region that is reserved at the start. With a region for each object, Windows needed hours to
/// clean up after a program with a million of them, and nothing could interrupt that. There is also a limit for the number
/// of objects.
/// </para>
/// <para>
/// On Linux (ADR-0015) mmap reserves the region with PROT_NONE, mprotect makes the pages of an object accessible and
/// inaccessible again at its free, and madvise gives their memory back. The region is never unmapped. Unlike Windows, the
/// Linux heap checks every call to the system: if one fails, it writes its own message and ends with
/// <see cref="EnvironmentFailure"/>, which the tests report as a failure of the test environment, never as a crash.
/// </para>
/// </summary>
internal static class CheckedHeap
{
    /// <summary>Separates the output of the program from the counters. SafeSharp programs under test do not write it.</summary>
    private const char Marker = '\x01';

    /// <summary>
    /// A character that a program can write to ask for the number of its live objects. On .NET and on the normal heap it is
    /// only a character, which <see cref="WithoutMarkers"/> removes.
    /// </summary>
    public const char CountMarker = '\x02';

    /// <summary>The digits after each marker. They are enough for <see cref="MaxObjects"/>.</summary>
    private const int CountDigits = 6;

    private const long RegionSize = 1L << 40;
    private const int MaxObjects = 200_000;
    private const int TooManyObjects = 99;

    /// <summary>
    /// The status of the Linux heap when the system refuses it something. It is neither a signal, the SIGSEGV that the
    /// tests of crashes expect, nor 134, the status of a failing program, nor <see cref="TooManyObjects"/>.
    /// </summary>
    public const int EnvironmentFailure = 125;

    /// <summary>
    /// The status of the Linux heap when a program frees an address that the heap did not return, if the 16 bytes in front
    /// of the address can be read. If they cannot, as for an address in a guard page or just behind a freed object, the
    /// free itself ends with SIGSEGV. A write into the header in front of an object, which no guard page protects, is
    /// reported here, at the free, only if it makes the header invalid. A header that still looks valid, for example one
    /// with a larger size in whole pages, makes the free decommit other pages: unnoticed, or with a SIGSEGV later and
    /// elsewhere.
    /// </summary>
    public const int InvalidFree = 98;

    /// <summary>Starts the message of the Linux heap on standard error. The messages of SafeSharp programs start otherwise.</summary>
    public const string FailurePrefix = "checked heap: ";

    // The values of glibc's <sys/mman.h> on x86-64 Linux.
    private const int ProtectionNone = 0; // PROT_NONE
    private const int ProtectionReadWrite = 0x1 | 0x2; // PROT_READ | PROT_WRITE
    private const int ReserveFlags = 0x02 | 0x20 | 0x4000; // MAP_PRIVATE | MAP_ANONYMOUS | MAP_NORESERVE
    private const int DoNotNeed = 4; // MADV_DONTNEED

    /// <summary>The size of the base pages of x86-64, which Linux does not change.</summary>
    private const int PageSize = 4096;

    /// <summary>The address and size of the object's pages, in front of the object.</summary>
    private const int HeaderSize = 16;

    private const string ReserveFailed = FailurePrefix + "mmap failed";
    private const string ProtectFailed = FailurePrefix + "mprotect failed";
    private const string ReleaseFailed = FailurePrefix + "madvise failed";
    private const string WriteFailed = FailurePrefix + "write failed";
    private const string TooLarge = FailurePrefix + "an object does not fit into the region";
    private const string NotAllocated = FailurePrefix + "free of an address that the heap did not allocate";
    private const string ErrorNumber = ", errno ";

    /// <summary>The emitter gives every function of a Linux module these stack probes (ADR-0015); the heap uses them too.</summary>
    private const string StackProbes = "attributes #0 = { \"probe-stack\"=\"inline-asm\" }\n";

    private static readonly string WindowsRuntime = $$"""

        declare ptr @VirtualAlloc(ptr, i64, i32, i32)
        declare i32 @VirtualFree(ptr, i64, i32)
        declare i32 @SetErrorMode(i32)
        declare void @ExitProcess(i32)
        declare ptr @_ui64toa(i64, ptr, i32)
        declare i64 @strlen(ptr)

        @checked_allocated = internal global i64 0
        @checked_freed = internal global i64 0
        @checked_place = internal global ptr null
        @checked_marker = internal constant [1 x i8] c"\01"
        @checked_separator = internal constant [1 x i8] c"/"

        define internal ptr @checked_calloc(i64 %count, i64 %size) {
          %n = load i64, ptr @checked_allocated
          %excessive = icmp uge i64 %n, {{MaxObjects}}
          br i1 %excessive, label %end, label %allocate
        end:
          call void @ExitProcess(i32 {{TooManyObjects}})
          br label %allocate
        allocate:
          %bytes = mul i64 %count, %size
          %with_header = add i64 %bytes, 4111
          %committed = and i64 %with_header, -4096
          %occupied = add i64 %committed, 4096
          %base = load ptr, ptr @checked_place
          %next_place = getelementptr i8, ptr %base, i64 %occupied
          store ptr %next_place, ptr @checked_place
          %first = call ptr @VirtualAlloc(ptr %base, i64 %committed, i32 4096, i32 4)
          %offset = sub i64 %committed, %bytes
          %object = getelementptr i8, ptr %first, i64 %offset
          %base_slot = getelementptr i8, ptr %object, i64 -16
          store volatile ptr %base, ptr %base_slot, align 1
          %size_slot = getelementptr i8, ptr %object, i64 -8
          store volatile i64 %committed, ptr %size_slot, align 1
          %next = add i64 %n, 1
          store i64 %next, ptr @checked_allocated
          ret ptr %object
        }

        define internal void @checked_free(ptr %object) {
          %missing = icmp eq ptr %object, null
          br i1 %missing, label %done, label %free
        free:
          %base_slot = getelementptr i8, ptr %object, i64 -16
          %base = load volatile ptr, ptr %base_slot, align 1
          %size_slot = getelementptr i8, ptr %object, i64 -8
          %committed = load volatile i64, ptr %size_slot, align 1
          %ignored = call i32 @VirtualFree(ptr %base, i64 %committed, i32 16384)
          %n = load i64, ptr @checked_freed
          %next = add i64 %n, 1
          store i64 %next, ptr @checked_freed
          br label %done
        done:
          ret void
        }

        define internal void @checked_print(i64 %value) {
          %buffer = alloca [32 x i8]
          %text = call ptr @_ui64toa(i64 %value, ptr %buffer, i32 10)
          %length = call i64 @strlen(ptr %text)
          %length32 = trunc i64 %length to i32
          %ignored = call i32 @_write(i32 1, ptr %text, i32 %length32)
          ret void
        }

        define i32 @main() {
          %mode = call i32 @SetErrorMode(i32 3)
          %region = call ptr @VirtualAlloc(ptr null, i64 {{RegionSize}}, i32 8192, i32 1)
          store ptr %region, ptr @checked_place
          %status = call i32 @checked_program()
          %marked = call i32 @_write(i32 1, ptr @checked_marker, i32 1)
          %allocated = load i64, ptr @checked_allocated
          call void @checked_print(i64 %allocated)
          %ignored = call i32 @_write(i32 1, ptr @checked_separator, i32 1)
          %freed = load i64, ptr @checked_freed
          call void @checked_print(i64 %freed)
          ret i32 %status
        }
        """;

    /// <summary>What the Linux heap calls in glibc. The module may declare some of them itself, but only like this.</summary>
    private static readonly string[] LinuxDeclarations =
    [
        "declare ptr @mmap(ptr, i64, i32, i32, i32, i64)\n",
        "declare i32 @mprotect(ptr, i64, i32)\n",
        "declare i32 @madvise(ptr, i64, i32)\n",
        "declare ptr @__errno_location()\n",
        "declare i64 @write(i32, ptr, i64)\n",
        "declare void @_exit(i32)\n",
    ];

    /// <summary>
    /// The heap of <see cref="WindowsRuntime"/> on glibc. Each live object needs two mappings, its pages and the guard page
    /// behind them, so vm.max_map_count, usually 65,530, allows about 32,750 live objects. The pages of a freed object
    /// must merge again with the mappings around them, or every object ever written would keep a mapping. Two things make
    /// that possible. MAP_NORESERVE: without it, the kernel accounts the pages that mprotect makes writable and marks them,
    /// and marked mappings do not merge with unmarked ones. And the first page is written once at the start, which gives
    /// the whole region one anon_vma that every later split shares; otherwise each object written next to untouched pages
    /// gets an anon_vma of its own, and mappings with different ones do not merge. Objects start behind that page.
    /// MAP_FAILED is -1, not null. A size that does not fit into the region, also one whose product overflows, is refused
    /// before any arithmetic on addresses. A free checks the header before it trusts it. The counters are written with one
    /// write, after the program.
    /// </summary>
    private static readonly string LinuxRuntime = $$"""

        @checked_allocated = internal global i64 0
        @checked_freed = internal global i64 0
        @checked_start = internal global ptr null
        @checked_place = internal global ptr null
        @checked_end = internal global ptr null
        @checked_mmap_failed = internal constant [{{ReserveFailed.Length}} x i8] c"{{ReserveFailed}}"
        @checked_mprotect_failed = internal constant [{{ProtectFailed.Length}} x i8] c"{{ProtectFailed}}"
        @checked_madvise_failed = internal constant [{{ReleaseFailed.Length}} x i8] c"{{ReleaseFailed}}"
        @checked_write_failed = internal constant [{{WriteFailed.Length}} x i8] c"{{WriteFailed}}"
        @checked_too_large = internal constant [{{TooLarge.Length}} x i8] c"{{TooLarge}}"
        @checked_not_allocated = internal constant [{{NotAllocated.Length}} x i8] c"{{NotAllocated}}"
        @checked_errno = internal constant [{{ErrorNumber.Length}} x i8] c"{{ErrorNumber}}"

        define internal ptr @checked_digits(i64 %value, ptr %end) #0 {
        entry:
          br label %digit
        digit:
          %rest = phi i64 [ %value, %entry ], [ %next_rest, %digit ]
          %after = phi ptr [ %end, %entry ], [ %place, %digit ]
          %remainder = urem i64 %rest, 10
          %next_rest = udiv i64 %rest, 10
          %code = add i64 %remainder, 48
          %character = trunc i64 %code to i8
          %place = getelementptr i8, ptr %after, i64 -1
          store i8 %character, ptr %place
          %more = icmp ne i64 %next_rest, 0
          br i1 %more, label %digit, label %done
        done:
          ret ptr %place
        }

        define internal void @checked_fail(ptr %message, i64 %length, i1 %with_errno, i32 %status) #0 {
        entry:
          %error = call ptr @__errno_location()
          %number = load i32, ptr %error
          %buffer = alloca [32 x i8]
          %end = getelementptr i8, ptr %buffer, i64 32
          %line_end = getelementptr i8, ptr %end, i64 -1
          store i8 10, ptr %line_end
          %written_message = call i64 @write(i32 2, ptr %message, i64 %length)
          br i1 %with_errno, label %describe, label %finish
        describe:
          %written_label = call i64 @write(i32 2, ptr @checked_errno, i64 {{ErrorNumber.Length}})
          %wide = zext i32 %number to i64
          %digits = call ptr @checked_digits(i64 %wide, ptr %line_end)
          br label %finish
        finish:
          %start = phi ptr [ %line_end, %entry ], [ %digits, %describe ]
          %start_address = ptrtoint ptr %start to i64
          %end_address = ptrtoint ptr %end to i64
          %count = sub i64 %end_address, %start_address
          %written_rest = call i64 @write(i32 2, ptr %start, i64 %count)
          br label %exit
        exit:
          call void @_exit(i32 %status)
          br label %exit
        }

        define internal ptr @checked_calloc(i64 %count, i64 %size) #0 {
        entry:
          %n = load i64, ptr @checked_allocated
          %excessive = icmp uge i64 %n, {{MaxObjects}}
          br i1 %excessive, label %end, label %measure
        end:
          call void @_exit(i32 {{TooManyObjects}})
          br label %end
        measure:
          %wide_count = zext i64 %count to i128
          %wide_size = zext i64 %size to i128
          %wide_bytes = mul i128 %wide_count, %wide_size
          %beyond_region = icmp ugt i128 %wide_bytes, {{RegionSize}}
          br i1 %beyond_region, label %too_large, label %round
        round:
          %bytes = trunc i128 %wide_bytes to i64
          %with_header = add i64 %bytes, {{HeaderSize + PageSize - 1}}
          %committed = and i64 %with_header, {{-PageSize}}
          %occupied = add i64 %committed, {{PageSize}}
          %base = load ptr, ptr @checked_place
          %region_end = load ptr, ptr @checked_end
          %base_address = ptrtoint ptr %base to i64
          %end_address = ptrtoint ptr %region_end to i64
          %remaining = sub i64 %end_address, %base_address
          %fits = icmp ule i64 %occupied, %remaining
          br i1 %fits, label %protect, label %too_large
        too_large:
          call void @checked_fail(ptr @checked_too_large, i64 {{TooLarge.Length}}, i1 false, i32 {{EnvironmentFailure}})
          br label %too_large
        protect:
          %next_place = getelementptr i8, ptr %base, i64 %occupied
          store ptr %next_place, ptr @checked_place
          %protected = call i32 @mprotect(ptr %base, i64 %committed, i32 {{ProtectionReadWrite}})
          %refused = icmp ne i32 %protected, 0
          br i1 %refused, label %cannot_protect, label %place
        cannot_protect:
          call void @checked_fail(ptr @checked_mprotect_failed, i64 {{ProtectFailed.Length}}, i1 true, i32 {{EnvironmentFailure}})
          br label %cannot_protect
        place:
          %offset = sub i64 %committed, %bytes
          %object = getelementptr i8, ptr %base, i64 %offset
          %base_slot = getelementptr i8, ptr %object, i64 -16
          store volatile ptr %base, ptr %base_slot, align 1
          %size_slot = getelementptr i8, ptr %object, i64 -8
          store volatile i64 %committed, ptr %size_slot, align 1
          %next = add i64 %n, 1
          store i64 %next, ptr @checked_allocated
          ret ptr %object
        }

        define internal void @checked_free(ptr %object) #0 {
        entry:
          %missing = icmp eq ptr %object, null
          br i1 %missing, label %done, label %check
        check:
          %base_slot = getelementptr i8, ptr %object, i64 -16
          %base = load volatile ptr, ptr %base_slot, align 1
          %size_slot = getelementptr i8, ptr %object, i64 -8
          %committed = load volatile i64, ptr %size_slot, align 1
          %start = load ptr, ptr @checked_start
          %place = load ptr, ptr @checked_place
          %start_address = ptrtoint ptr %start to i64
          %place_address = ptrtoint ptr %place to i64
          %base_address = ptrtoint ptr %base to i64
          %object_address = ptrtoint ptr %object to i64
          %base_offset = and i64 %base_address, {{PageSize - 1}}
          %size_offset = and i64 %committed, {{PageSize - 1}}
          %available = sub i64 %place_address, %base_address
          %object_offset = sub i64 %object_address, %base_address
          %whole_pages = icmp eq i64 %base_offset, 0
          %whole_size = icmp eq i64 %size_offset, 0
          ; Implied by the others: an address at least 16 bytes behind the base and inside the pages needs pages, and whole
          ; ones then mean at least one page. Kept as a statement of what a header must say.
          %some_pages = icmp ne i64 %committed, 0
          %after_start = icmp uge i64 %base_address, %start_address
          %before_place = icmp ult i64 %base_address, %place_address
          %allocated_pages = icmp ule i64 %committed, %available
          %after_header = icmp uge i64 %object_offset, {{HeaderSize}}
          %inside_pages = icmp ule i64 %object_offset, %committed
          %valid1 = and i1 %whole_pages, %whole_size
          %valid2 = and i1 %valid1, %some_pages
          %valid3 = and i1 %valid2, %after_start
          %valid4 = and i1 %valid3, %before_place
          %valid5 = and i1 %valid4, %allocated_pages
          %valid6 = and i1 %valid5, %after_header
          %valid = and i1 %valid6, %inside_pages
          br i1 %valid, label %free, label %invalid
        invalid:
          call void @checked_fail(ptr @checked_not_allocated, i64 {{NotAllocated.Length}}, i1 false, i32 {{InvalidFree}})
          br label %invalid
        free:
          %protected = call i32 @mprotect(ptr %base, i64 %committed, i32 {{ProtectionNone}})
          %refused = icmp ne i32 %protected, 0
          br i1 %refused, label %cannot_protect, label %release
        cannot_protect:
          call void @checked_fail(ptr @checked_mprotect_failed, i64 {{ProtectFailed.Length}}, i1 true, i32 {{EnvironmentFailure}})
          br label %cannot_protect
        release:
          %released = call i32 @madvise(ptr %base, i64 %committed, i32 {{DoNotNeed}})
          %kept = icmp ne i32 %released, 0
          br i1 %kept, label %cannot_release, label %count
        cannot_release:
          call void @checked_fail(ptr @checked_madvise_failed, i64 {{ReleaseFailed.Length}}, i1 true, i32 {{EnvironmentFailure}})
          br label %cannot_release
        count:
          %n = load i64, ptr @checked_freed
          %next = add i64 %n, 1
          store i64 %next, ptr @checked_freed
          br label %done
        done:
          ret void
        }

        define internal void @checked_report() #0 {
        entry:
          %buffer = alloca [64 x i8]
          %end = getelementptr i8, ptr %buffer, i64 64
          %freed = load i64, ptr @checked_freed
          %freed_digits = call ptr @checked_digits(i64 %freed, ptr %end)
          %separator = getelementptr i8, ptr %freed_digits, i64 -1
          store i8 47, ptr %separator
          %allocated = load i64, ptr @checked_allocated
          %allocated_digits = call ptr @checked_digits(i64 %allocated, ptr %separator)
          %marker = getelementptr i8, ptr %allocated_digits, i64 -1
          store i8 {{(int)Marker}}, ptr %marker
          %start_address = ptrtoint ptr %marker to i64
          %end_address = ptrtoint ptr %end to i64
          %length = sub i64 %end_address, %start_address
          %written = call i64 @write(i32 1, ptr %marker, i64 %length)
          %complete = icmp eq i64 %written, %length
          br i1 %complete, label %done, label %incomplete
        incomplete:
          %refused = icmp eq i64 %written, -1
          call void @checked_fail(ptr @checked_write_failed, i64 {{WriteFailed.Length}}, i1 %refused, i32 {{EnvironmentFailure}})
          br label %incomplete
        done:
          ret void
        }

        define i32 @main() #0 {
        entry:
          %region = call ptr @mmap(ptr null, i64 {{RegionSize}}, i32 {{ProtectionNone}}, i32 {{ReserveFlags}}, i32 -1, i64 0)
          %address = ptrtoint ptr %region to i64
          %refused = icmp eq i64 %address, -1
          br i1 %refused, label %cannot_reserve, label %run
        cannot_reserve:
          call void @checked_fail(ptr @checked_mmap_failed, i64 {{ReserveFailed.Length}}, i1 true, i32 {{EnvironmentFailure}})
          br label %cannot_reserve
        run:
          %opened = call i32 @mprotect(ptr %region, i64 {{PageSize}}, i32 {{ProtectionReadWrite}})
          %open_refused = icmp ne i32 %opened, 0
          br i1 %open_refused, label %cannot_protect, label %prime
        cannot_protect:
          call void @checked_fail(ptr @checked_mprotect_failed, i64 {{ProtectFailed.Length}}, i1 true, i32 {{EnvironmentFailure}})
          br label %cannot_protect
        prime:
          store volatile i8 1, ptr %region
          %closed = call i32 @mprotect(ptr %region, i64 {{PageSize}}, i32 {{ProtectionNone}})
          %close_refused = icmp ne i32 %closed, 0
          br i1 %close_refused, label %cannot_protect, label %release
        release:
          %released = call i32 @madvise(ptr %region, i64 {{PageSize}}, i32 {{DoNotNeed}})
          %kept = icmp ne i32 %released, 0
          br i1 %kept, label %cannot_release, label %start
        cannot_release:
          call void @checked_fail(ptr @checked_madvise_failed, i64 {{ReleaseFailed.Length}}, i1 true, i32 {{EnvironmentFailure}})
          br label %cannot_release
        start:
          %first = getelementptr i8, ptr %region, i64 {{PageSize}}
          store ptr %first, ptr @checked_start
          store ptr %first, ptr @checked_place
          %region_end = getelementptr i8, ptr %region, i64 {{RegionSize}}
          store ptr %region_end, ptr @checked_end
          %status = call i32 @checked_program()
          call void @checked_report()
          ret i32 %status
        }
        """;

    /// <summary>
    /// Takes the place of the function of the runtime that writes a character, and writes the number of live objects behind
    /// each marker. The heap itself writes nothing before the program ends.
    /// </summary>
    private const string CountingWrite = $$"""

        define internal void @safesharp_write_character(i16 %character) ATTRIBUTES{
        entry:
          call void @checked_write_character(i16 %character)
          %is_marker = icmp eq i16 %character, 2
          br i1 %is_marker, label %count, label %done
        count:
          %allocated = load i64, ptr @checked_allocated
          %freed = load i64, ptr @checked_freed
          %live = sub i64 %allocated, %freed
          br label %digit
        digit:
          %rest = phi i64 [ %live, %count ], [ %next_rest, %digit ]
          %unit = phi i64 [ 100000, %count ], [ %next_unit, %digit ]
          %value = udiv i64 %rest, %unit
          %next_rest = urem i64 %rest, %unit
          %code = add i64 %value, 48
          %written = trunc i64 %code to i16
          call void @checked_write_character(i16 %written)
          %next_unit = udiv i64 %unit, 10
          %more = icmp ne i64 %next_unit, 0
          br i1 %more, label %digit, label %done
        done:
          ret void
        }
        """;

    /// <summary>
    /// For programs with threads, see ADR-0038: one thread at a time uses the heap. Sizes are multiples of 8, because the atomic counts
    /// of strings and the locks need such addresses. So a write of up to 6 bytes past the end of a string is not noticed here. Programs
    /// without threads use the same library and notice it.
    /// </summary>
    private const string HeapForThreads = """

        declare i32 @YIELD()

        @checked_lock = internal global i32 0

        define internal void @checked_enter() ATTRIBUTES{
        entry:
          br label %try
        try:
          %before = atomicrmw xchg ptr @checked_lock, i32 1 acquire
          %is_free = icmp eq i32 %before, 0
          br i1 %is_free, label %done, label %wait
        wait:
          %ignored = call i32 @YIELD()
          br label %try
        done:
          ret void
        }

        define internal ptr @checked_calloc(i64 %count, i64 %size) ATTRIBUTES{
        entry:
          %bytes = mul i64 %count, %size
          %with_rest = add i64 %bytes, 7
          %rounded = and i64 %with_rest, -8
          %all = or i64 %count, %size
          %is_small = icmp ult i64 %all, 4294967296
          %used_count = select i1 %is_small, i64 1, i64 %count
          %used_size = select i1 %is_small, i64 %rounded, i64 %size
          call void @checked_enter()
          %object = call ptr @checked_calloc_alone(i64 %used_count, i64 %used_size)
          store atomic i32 0, ptr @checked_lock release, align 4
          ret ptr %object
        }

        define internal void @checked_free(ptr %object) ATTRIBUTES{
        entry:
          call void @checked_enter()
          call void @checked_free_alone(ptr %object)
          store atomic i32 0, ptr @checked_lock release, align 4
          ret void
        }
        """;

    private static readonly Lazy<NativeToolchain> Toolchain = new(NativeToolchain.Locate);

    /// <summary>What a program without the checked heap wrote besides the markers.</summary>
    public static string WithoutMarkers(string output) => output.Replace($"{CountMarker}", "", StringComparison.Ordinal);

    public static CheckedRun Run(string source, OptimizationLevel level, string input = "") => RunModule(EmitModule(source), level, input);

    /// <summary>Runs a program that asks for the number of its live objects with <see cref="CountMarker"/>.</summary>
    public static CheckedRun RunCounting(string module, OptimizationLevel level)
    {
        const string Definition = "define internal void @safesharp_write_character(i16 %character)";
        string instrumented = Instrument(module);
        Assert.Equal(2, instrumented.Split(Definition).Length);
        instrumented = instrumented.Replace(Definition, Definition.Replace("safesharp", "checked", StringComparison.Ordinal), StringComparison.Ordinal)
            + CountingWrite.Replace("ATTRIBUTES", HostTarget.Target == NativeTarget.LinuxX64 ? "#0 " : "", StringComparison.Ordinal).ReplaceLineEndings("\n") + "\n";
        var run = Judge(Execute(instrumented, level));
        string[] parts = run.Process.StandardOutput.Split(CountMarker);
        return run with
        {
            Process = run.Process with { StandardOutput = parts[0] + string.Concat(parts.Skip(1).Select(p => p[CountDigits..])) },
            Live = [.. parts.Skip(1).Select(p => int.Parse(p[..CountDigits], CultureInfo.InvariantCulture))],
        };
    }

    /// <summary>The module exactly as the command line writes it.</summary>
    public static string EmitModule(string source)
    {
        using var directory = new TempDirectory();
        string module = directory.PathOf("program.ll");
        var result = SafeSharpCli.RunInProcess("emit-llvm", source, "-o", module);
        Assert.True(result.Succeeded, result.AllOutput);
        return File.ReadAllText(module);
    }

    public static CheckedRun RunModule(string module, OptimizationLevel level, string input = "") =>
        Judge(Execute(Instrument(module), level, input));

    /// <summary>The module with the checked heap of this host in place of calloc and free.</summary>
    public static string Instrument(string module) => Instrument(module, HostTarget.Target);

    public static string Instrument(string module, NativeTarget target)
    {
        // The functions are renamed so that LLVM does not apply what it knows about the real ones.
        string instrumented = module;
        string start = target == NativeTarget.WindowsX64 ? "wmain" : "main";
        bool hasArguments = module.Contains($"define i32 @{start}(i32 %count, ptr %arguments)", StringComparison.Ordinal);
        if (hasArguments)
        {
            Replace($"define i32 @{start}(i32 %count, ptr %arguments)", "define internal i32 @checked_program(i32 %count, ptr %arguments)");
        }
        else
        {
            Replace("define i32 @main()", "define internal i32 @checked_program()");
        }

        instrumented = instrumented
            .Replace("declare ptr @calloc(i64, i64)\n", "", StringComparison.Ordinal)
            .Replace("declare void @free(ptr)\n", "", StringComparison.Ordinal)
            .Replace("@calloc(", "@checked_calloc(", StringComparison.Ordinal)
            .Replace("@free(", "@checked_free(", StringComparison.Ordinal);

        bool hasThreads = module.Contains("@safesharp_run_threads(", StringComparison.Ordinal) || module.Contains("@safesharp_start_thread(", StringComparison.Ordinal);
        string heap = target == NativeTarget.WindowsX64 ? WindowsRuntime : LinuxRuntime;
        if (hasArguments)
        {
            Assert.Contains("define i32 @main()", heap, StringComparison.Ordinal);
            Assert.Contains("call i32 @checked_program()", heap, StringComparison.Ordinal);
            heap = heap.Replace("define i32 @main()", $"define i32 @{start}(i32 %count, ptr %arguments)", StringComparison.Ordinal)
                .Replace("call i32 @checked_program()", "call i32 @checked_program(i32 %count, ptr %arguments)", StringComparison.Ordinal);
        }

        if (hasThreads)
        {
            heap = heap.Replace(" @checked_calloc(", " @checked_calloc_alone(", StringComparison.Ordinal).Replace(" @checked_free(", " @checked_free_alone(", StringComparison.Ordinal)
                + "\n" + HeapForThreads.ReplaceLineEndings("\n").Replace("ATTRIBUTES", target == NativeTarget.LinuxX64 ? "#0 " : "", StringComparison.Ordinal)
                    .Replace("YIELD", target == NativeTarget.LinuxX64 ? "sched_yield" : "SwitchToThread", StringComparison.Ordinal)
                + "\n";
        }

        if (target == NativeTarget.WindowsX64)
        {
            // A program without a heap and without output does not need this function itself.
            const string Write = "declare i32 @_write(i32, ptr, i32)\n";
            string write = instrumented.Contains(Write, StringComparison.Ordinal) ? "" : Write;
            return instrumented + heap + write;
        }

        Assert.Equal(NativeTarget.LinuxX64, target);
        Assert.Equal(PageSize, Environment.SystemPageSize);
        Assert.Contains(StackProbes, instrumented, StringComparison.Ordinal);
        return instrumented + heap + "\n" + string.Concat(LinuxDeclarations.Select(Declare));

        // The module may already declare what the heap needs, but not differently.
        string Declare(string declaration)
        {
            if (instrumented.Contains(declaration, StringComparison.Ordinal))
            {
                return "";
            }

            string symbol = declaration[declaration.IndexOf('@')..(declaration.IndexOf('(') + 1)];
            Assert.False(instrumented.Contains(symbol, StringComparison.Ordinal), $"the module uses {symbol} but not as '{declaration.Trim()}'");
            return declaration;
        }

        void Replace(string oldText, string newText)
        {
            Assert.Equal(2, instrumented.Split(oldText).Length);
            instrumented = instrumented.Replace(oldText, newText, StringComparison.Ordinal);
        }
    }

    /// <summary>
    /// Separates the output of an instrumented program from the counters. A failure of the checked heap itself, or a
    /// program that needs more objects than it has, fails the test.
    /// </summary>
    public static CheckedRun Judge(ProcessResult process)
    {
        Assert.False(
            process.ExitCode == TooManyObjects && !process.StandardOutput.Contains(Marker, StringComparison.Ordinal),
            $"the program creates more than {MaxObjects} objects, which is too much for the checked heap");
        Assert.False(
            IsEnvironmentFailure(process),
            $"the checked heap failed, which is a failure of the test environment, not of the program: {process.StandardError.Trim()}");
        Assert.False(
            IsHeapFailure(process, InvalidFree),
            $"the program freed an address that the checked heap did not allocate: {process.StandardError.Trim()}");
        if (process.StandardOutput.Split(Marker) is not [var output, var counters])
        {
            return new CheckedRun(process, null, null, []);
        }

        long[] counts = [.. counters.Split('/').Select(c => long.Parse(c, CultureInfo.InvariantCulture))];
        return new CheckedRun(process with { StandardOutput = output }, counts[0], counts[1], []);
    }

    public static bool IsEnvironmentFailure(ProcessResult process) => IsHeapFailure(process, EnvironmentFailure);

    /// <summary>The status, and a line of standard error that starts with <see cref="FailurePrefix"/>.</summary>
    public static bool IsHeapFailure(ProcessResult process, int status) =>
        process.ExitCode == status && $"\n{process.StandardError}".Contains($"\n{FailurePrefix}", StringComparison.Ordinal);

    public static ProcessResult Execute(string module, OptimizationLevel level, string input = "")
    {
        using var directory = new TempDirectory();
        string executable = directory.PathOf("program.exe");
        Build(module, level, executable);
        return NativeProgram.Execute(executable, input);
    }

    public static void Build(string module, OptimizationLevel level, string executable) =>
        new NativeBackend(Toolchain.Value).Build(module, level, executable);
}

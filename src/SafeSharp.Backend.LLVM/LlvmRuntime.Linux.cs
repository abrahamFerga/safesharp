namespace SafeSharp.Backend.LLVM;

/// <summary>
/// The runtime on glibc of ADR-0015. Every function that calls the C runtime of Windows has a counterpart here with the
/// same signature; all other functions are shared. Declarations and constants are those of glibc on x86-64, where
/// <c>size_t</c> and <c>ssize_t</c> have 64 bits. They belong to the trusted code; LinuxRuntimeTests compares them with
/// the system's C headers.
/// </summary>
internal sealed partial class LlvmRuntime
{
    /// <summary>Called first by <c>main</c> of a Linux program that writes, see <see cref="StartFunctions"/>.</summary>
    public const string IgnoreBrokenPipe = "ignore_broken_pipe";

    /// <summary>Runs the program on a thread of its own and returns its status; <c>main</c> calls it (ADR-0015, step 5).</summary>
    public const string RunMainThread = "run_main_thread";

    /// <summary>Called by <c>main</c> of a Linux program that allocates, before its thread starts.</summary>
    public const string UseOneHeap = "use_one_heap";

    private const string ThreadNotStarted = "thread_not_started";
    private const string CannotWrite = "cannot_write";
    private const string CannotRead = "cannot_read";
    private const string WriteAll = "write_all";
    private const string WaitForOutput = "wait_for_output";
    private const string ErrorNumber = "error_number";
    private const string CPoll = "c_poll";
    private const string COpen = "c_open";
    private const string CClose = "c_close";
    private const string CLock = "c_lock";
    private const string CTruncate = "c_truncate";
    private const string CSocket = "c_socket";
    private const string CPause = "c_pause";
    private const string CThreads = "c_threads";
    private const string CMutexLock = "c_mutex_lock";
    private const string CMutexUnlock = "c_mutex_unlock";
    private const string CThisThread = "c_this_thread";
    private const string CConditionWait = "c_condition_wait";
    private const string CConditionBroadcast = "c_condition_broadcast";

    /// <summary><c>pthread_mutex_t</c>, <c>pthread_cond_t</c> and the <c>pthread_t</c> of the thread that has the lock, or zero (ADR-0054).</summary>
    internal const string LinuxLock = "{ [5 x i64], [6 x i64], i64 }";
    private const string CSetOption = "c_set_option";
    private const string CBind = "c_bind";
    private const string CListen = "c_listen";
    private const string CSocketName = "c_socket_name";
    private const string CAccept = "c_accept";
    private const string SetOption = "set_option";
    private const string SetTimeLimit = "set_time_limit";

    /// <summary><c>EINTR</c>: a signal interrupted the call before it did anything.</summary>
    internal const int Interrupted = 4;

    /// <summary><c>EAGAIN</c>, which is also <c>EWOULDBLOCK</c>: the descriptor is non-blocking and not ready.</summary>
    internal const int TryAgain = 11;

    /// <summary><c>EPIPE</c>: the pipe has no reader any more. Not an error, as on .NET (ADR-0019).</summary>
    internal const int BrokenPipe = 32;

    /// <summary><c>POLLOUT</c>.</summary>
    internal const int PollOutput = 4;

    /// <summary><c>SIGPIPE</c>.</summary>
    internal const int BrokenPipeSignal = 13;

    /// <summary><c>SIG_IGN</c>, a handler that is the address 1.</summary>
    internal const int IgnoreSignal = 1;

    /// <summary><c>EISDIR</c>, <c>EINVAL</c>.</summary>
    internal const int IsFolder = 21;
    internal const int InvalidArgument = 22;

    /// <summary><c>O_RDONLY | O_CLOEXEC</c>: programs that this one starts do not get the file.</summary>
    internal const int OpenExisting = 0x80000;

    /// <summary><c>O_WRONLY | O_CREAT | O_CLOEXEC</c>. Without <c>O_TRUNC</c>, because the lock comes first.</summary>
    internal const int OpenNew = 0x80041;

    /// <summary>The permissions of a new file, <c>0666</c>, from which the system takes those that the user does not want.</summary>
    internal const int NewFileMode = 438;

    /// <summary><c>O_PATH | O_CLOEXEC</c>: only the name, without access to what is there.</summary>
    internal const int OpenNothing = 0x280000;

    /// <summary>The most bytes that one <c>write</c> takes, <c>MAX_RW_COUNT</c>.</summary>
    internal const int MostWritten = 0x7ffff000;

    /// <summary><c>MSG_DONTWAIT</c>, <c>ENOTSOCK</c>.</summary>
    internal const int DoNotWait = 0x40;
    internal const int NoSocket = 88;

    private const string TextUnit = "text_unit";
    private const string ReadClock = "read_clock";

    /// <summary><c>CLOCK_MONOTONIC</c>, and <c>CLOCK_MONOTONIC_COARSE</c>, which is only as exact as the ticks of the system.</summary>
    internal const int SteadyClock = 1;
    internal const int CoarseClock = 6;

    private const string ReserveStandard = "reserve_standard";

    /// <summary><c>SOCK_CLOEXEC</c>, and with <c>SOCK_STREAM</c>.</summary>
    internal const int CloseOnExecute = 0x80000;
    internal const int ClosedSocketType = 0x80001;

    /// <summary><c>SOL_SOCKET</c>, <c>SO_REUSEADDR</c>, <c>SO_RCVTIMEO</c>, <c>SO_SNDTIMEO</c>, <c>ECONNABORTED</c>.</summary>
    internal const int SocketLevel = 1;
    internal const int ReuseAddress = 2;
    internal const int ReceiveTimeLimit = 20;
    internal const int SendTimeLimit = 21;
    internal const int ConnectionAborted = 103;

    /// <summary><c>LOCK_SH | LOCK_NB</c>.</summary>
    internal const int SharedLock = 5;

    /// <summary><c>struct pollfd</c>: the descriptor, the events to wait for, and those that occurred.</summary>
    internal const string PollRequest = "{ i32, i16, i16 }";

    /// <summary>The stack of the program's thread: the 64 MiB that the linker reserves on Windows (ADR-0010).</summary>
    internal const long ThreadStack = 64L * 1024 * 1024;

    /// <summary>
    /// The guard area below the stack. No frame of the program can jump over it, because every function of the module has
    /// stack probes; the frames of glibc that run on the thread are small.
    /// </summary>
    internal const long ThreadGuard = 64 * 1024;

    /// <summary><c>M_ARENA_MAX</c> of glibc's <c>malloc.h</c>, the option of <c>mallopt</c> that limits the arenas.</summary>
    internal const int ArenaLimit = -8;

    /// <summary>The functions that <c>main</c> calls before the program, if the program uses them.</summary>
    public static readonly string[] StartFunctions = [KeepStackForOverflow, SetBinaryMode, IgnoreBrokenPipe, UseOneHeap, ReserveStandard];

    /// <summary>The functions of the Windows table that call the C runtime of Windows.</summary>
    private static readonly HashSet<string> WindowsOnly = [CWrite, CRead, SetBinaryMode, Fail, WriteBytes, FillInput];

    private static readonly Function[] LinuxFunctions =
    [
        new(CWrite, [IgnoreBrokenPipe], "declare i64 @write(i32, ptr, i64)"),
        new(CRead, [], "declare i64 @read(i32, ptr, i64)"),

        // A write to a closed pipe would end the program with SIGPIPE. .NET ignores the signal, so the write fails with
        // EPIPE instead and is ignored. Windows has no such signal; its _write simply fails.
        new(IgnoreBrokenPipe, [], $$"""
            declare ptr @signal(i32, ptr)

            define internal void @safesharp_ignore_broken_pipe() {
            entry:
              %previous = call ptr @signal(i32 {{BrokenPipeSignal}}, ptr inttoptr (i64 {{IgnoreSignal}} to ptr))
              ret void
            }
            """),

        // errno is a variable of each thread; glibc gives its address.
        new(ErrorNumber, [], """
            declare ptr @__errno_location()

            define internal i32 @safesharp_error_number() {
            entry:
              %location = call ptr @__errno_location()
              %value = load i32, ptr %location
              ret i32 %value
            }
            """),

        new(CPoll, [], "declare i32 @poll(ptr, i64, i32)"),

        // Waits until the descriptor can be written, as .NET does after EAGAIN. Returns false if poll fails for another
        // reason than a signal, where .NET would write again and could repeat this forever.
        new(WaitForOutput, [CPoll, ErrorNumber], $$"""
            define internal i1 @safesharp_wait_for_output(i32 %descriptor) {
            entry:
              %request = alloca {{PollRequest}}
              br label %wait
            wait:
              %events = getelementptr {{PollRequest}}, ptr %request, i32 0, i32 1
              %occurred = getelementptr {{PollRequest}}, ptr %request, i32 0, i32 2
              store i32 %descriptor, ptr %request
              store i16 {{PollOutput}}, ptr %events
              store i16 0, ptr %occurred
              %result = call i32 @poll(ptr %request, i64 1, i32 -1)
              %failed = icmp slt i32 %result, 0
              br i1 %failed, label %error, label %ready
            error:
              %code = call i32 @safesharp_error_number()
              %interrupted = icmp eq i32 %code, {{Interrupted}}
              br i1 %interrupted, label %wait, label %give_up
            give_up:
              ret i1 false
            ready:
              ret i1 true
            }
            """),

        // Writes all bytes and returns true, also if the pipe has no reader any more (EPIPE), which .NET ignores as well.
        // Returns false after any other error (ADR-0019). write can write fewer bytes than it was asked to; the rest
        // follows. As .NET does, it repeats after EINTR and waits after EAGAIN. A result of zero and a failed poll are
        // errors here, where .NET would write again and could repeat that forever.
        new(WriteAll, [CWrite, ErrorNumber, WaitForOutput], $$"""
            define internal i1 @safesharp_write_all(i32 %descriptor, ptr %bytes, i64 %length) {
            entry:
              br label %next
            next:
              %offset = phi i64 [ 0, %entry ], [ %advanced, %advance ], [ %offset, %repeat ], [ %offset, %waited ]
              %complete = icmp uge i64 %offset, %length
              br i1 %complete, label %done, label %write
            write:
              %address = getelementptr i8, ptr %bytes, i64 %offset
              %remaining = sub i64 %length, %offset
              %written = call i64 @write(i32 %descriptor, ptr %address, i64 %remaining)
              %progress = icmp sgt i64 %written, 0
              br i1 %progress, label %advance, label %stopped
            advance:
              %advanced = add i64 %offset, %written
              br label %next
            stopped:
              %failed = icmp slt i64 %written, 0
              br i1 %failed, label %error, label %refused
            error:
              %code = call i32 @safesharp_error_number()
              %interrupted = icmp eq i32 %code, {{Interrupted}}
              br i1 %interrupted, label %repeat, label %blocked
            repeat:
              br label %next
            blocked:
              %busy = icmp eq i32 %code, {{TryAgain}}
              br i1 %busy, label %wait, label %closed
            wait:
              %ready = call i1 @safesharp_wait_for_output(i32 %descriptor)
              br i1 %ready, label %waited, label %refused
            waited:
              br label %next
            closed:
              %broken = icmp eq i32 %code, {{BrokenPipe}}
              br i1 %broken, label %done, label %refused
            done:
              ret i1 true
            refused:
              ret i1 false
            }
            """),

        // An error while writing the message is ignored: nothing could report it, and the status still tells the failure.
        // The loop keeps the block terminated without assuming that _exit does not return. Not inlined: a method that always
        // fails would then have no way out, for which some passes of LLVM need time that grows with the square of its size.
        new(Fail, [WriteAll, CExit, AddPlace], $$"""
            define internal void @safesharp_fail(ptr %message, i32 %length, ptr %at) noinline {
            entry:
              %buffer = alloca [{{FailureSize}} x i8]
              %size = call i32 @safesharp_add_place(ptr %buffer, ptr %message, i32 %length, ptr %at)
              %count = zext i32 %size to i64
              %ignored = call i1 @safesharp_write_all(i32 2, ptr %buffer, i64 %count)
              br label %exit
            exit:
              call void @_exit(i32 {{LlvmEmitter.FailureStatus}})
              br label %exit
            }
            """),
        Message(CannotWrite, "cannot write the output"),
        new(WriteBytes, [WriteAll, CannotWrite], $$"""
            @safesharp_descriptor = internal global i32 1

            define internal void @safesharp_write_bytes(ptr %bytes, i32 %length) {
            entry:
              %count = zext i32 %length to i64
              %descriptor = load i32, ptr @safesharp_descriptor
              %written = call i1 @safesharp_write_all(i32 %descriptor, ptr %bytes, i64 %count)
              br i1 %written, label %done, label %failed
            done:
              ret void
            failed:
              call void @safesharp_fail_{{CannotWrite}}(ptr null)
              br label %failed
            }
            """),

        new(SwitchMode, [], """
            define internal void @safesharp_switch_mode(i32 %descriptor) {
            entry:
              ret void
            }
            """),

        // ADR-0045. Main stores the arguments, and the C library has the environment. Both are lists of addresses of text that ends with a
        // zero; that of the environment ends with null. Nothing in a program can change them.
        new(ArgumentUnit, [Arguments, TextUnit], """
            define internal i64 @safesharp_argument_unit(i32 %argument, i32 %position) {
            entry:
              %arguments = load ptr, ptr @safesharp_arguments
              %index = zext i32 %argument to i64
              %following = add i64 %index, 1
              %address = getelementptr ptr, ptr %arguments, i64 %following
              %text = load ptr, ptr %address
              %unit = call i64 @safesharp_text_unit(ptr %text, i32 %position)
              ret i64 %unit
            }
            """),
        new(VariableUnit, [TextUnit], """
            @environ = external global ptr

            define internal i64 @safesharp_variable_unit(i32 %entry_index, i32 %position) {
            entry:
              %variables = load ptr, ptr @environ
              %missing = icmp eq ptr %variables, null
              br i1 %missing, label %end, label %look
            look:
              %index = zext i32 %entry_index to i64
              %address = getelementptr ptr, ptr %variables, i64 %index
              %text = load ptr, ptr %address
              %last = icmp eq ptr %text, null
              br i1 %last, label %end, label %read
            end:
              ret i64 -2
            read:
              %unit = call i64 @safesharp_text_unit(ptr %text, i32 %position)
              ret i64 %unit
            }
            """),
        new(TextUnit, [], """
            define internal i64 @safesharp_text_unit(ptr %text, i32 %position) {
            entry:
              %offset = zext i32 %position to i64
              %address = getelementptr i8, ptr %text, i64 %offset
              %byte = load i8, ptr %address
              %wide = zext i8 %byte to i64
              %ended = icmp eq i8 %byte, 0
              %unit = select i1 %ended, i64 -1, i64 %wide
              ret i64 %unit
            }
            """),
        new(AreUnitsEqual, [], """
            define internal i64 @safesharp_are_units_equal(i32 %left, i32 %right) {
            entry:
              %equal = icmp eq i32 %left, %right
              %wide = zext i1 %equal to i64
              ret i64 %wide
            }
            """),

        // clock_gettime cannot fail for these clocks and a valid address. .NET asks the same clocks.
        new(ReadClock, [], """
            declare i32 @clock_gettime(i32, ptr)

            define internal i64 @safesharp_read_clock(i32 %clock) {
            entry:
              %time = alloca { i64, i64 }
              store { i64, i64 } zeroinitializer, ptr %time
              %ignored = call i32 @clock_gettime(i32 %clock, ptr %time)
              %seconds = load i64, ptr %time
              %rest_address = getelementptr { i64, i64 }, ptr %time, i32 0, i32 1
              %rest = load i64, ptr %rest_address
              %whole = mul i64 %seconds, 1000000000
              %nanoseconds = add i64 %whole, %rest
              ret i64 %nanoseconds
            }
            """),
        new(TickCount, [ReadClock], $$"""
            define internal i64 @safesharp_tick_count() {
            entry:
              %nanoseconds = call i64 @safesharp_read_clock(i32 {{CoarseClock}})
              %milliseconds = sdiv i64 %nanoseconds, 1000000
              ret i64 %milliseconds
            }
            """),
        new(Timestamp, [ReadClock], $$"""
            define internal i64 @safesharp_timestamp() {
            entry:
              %nanoseconds = call i64 @safesharp_read_clock(i32 {{SteadyClock}})
              ret i64 %nanoseconds
            }
            """),
        new(TimestampFrequency, [], """
            define internal i64 @safesharp_timestamp_frequency() {
            entry:
              ret i64 1000000000
            }
            """),

        // The processors that the system lets the thread use: the bits of a cpu_set_t of 1,024 bytes, which is larger than glibc's own.
        // At least 1, also if the call fails.
        new(ProcessorCount, [], """
            declare i32 @sched_getaffinity(i32, i64, ptr)

            define internal i64 @safesharp_processor_count() {
            entry:
              %set = alloca [128 x i64]
              store [128 x i64] zeroinitializer, ptr %set
              %ignored = call i32 @sched_getaffinity(i32 0, i64 1024, ptr %set)
              br label %next
            next:
              %index = phi i64 [ 0, %entry ], [ %following, %next ]
              %total = phi i64 [ 0, %entry ], [ %sum, %next ]
              %address = getelementptr i64, ptr %set, i64 %index
              %bits = load i64, ptr %address
              %count = call i64 @llvm.ctpop.i64(i64 %bits)
              %sum = add i64 %total, %count
              %following = add i64 %index, 1
              %done = icmp eq i64 %following, 128
              br i1 %done, label %finish, label %next
            finish:
              %none = icmp eq i64 %sum, 0
              %result = select i1 %none, i64 1, i64 %sum
              ret i64 %result
            }
            """),

        new(CRandom, [], "declare i64 @getrandom(ptr, i64, i32)"),

        // ADR-0033: the seed of the hashes of strings, taken once. Zero means that there is none yet, so it is never the seed.
        // If two threads take one at the same time, both use that of the first.
        Message(NoRandomBytes, "cannot get random bytes"),
        new(RandomSeed, [CRandom, ErrorNumber, NoRandomBytes], """
            @safesharp_seed = internal global i64 0

            define internal i64 @safesharp_random_seed() {
            entry:
              %known = load atomic i64, ptr @safesharp_seed monotonic, align 8
              %missing = icmp eq i64 %known, 0
              br i1 %missing, label %take, label %done
            done:
              ret i64 %known
            take:
              %buffer = alloca i64
              br label %ask
            ask:
              %count = call i64 @getrandom(ptr %buffer, i64 8, i32 0)
              %complete = icmp eq i64 %count, 8
              br i1 %complete, label %read, label %stopped
            stopped:
              %code = call i32 @safesharp_error_number()
              %interrupted = icmp eq i32 %code, 4
              br i1 %interrupted, label %ask, label %failed
            read:
              %random = load i64, ptr %buffer
              br label %store
            store:
              %seed = or i64 %random, 1
              %exchange = cmpxchg ptr @safesharp_seed, i64 0, i64 %seed monotonic monotonic
              %earlier = extractvalue { i64, i1 } %exchange, 0
              %is_first = extractvalue { i64, i1 } %exchange, 1
              %chosen = select i1 %is_first, i64 %seed, i64 %earlier
              ret i64 %chosen
            failed:
              call void @safesharp_fail_no_random_bytes(ptr null)
              br label %failed
            }
            """),

        // Returns false at the end of the input. As .NET does, it repeats after EINTR; every other error, also EAGAIN, ends
        // the program, where .NET throws (ADR-0019).
        Message(CannotRead, "cannot read the input"),
        new(FillInput, [CRead, ErrorNumber, CannotRead], $$"""
            @safesharp_input = internal global [4096 x i8] zeroinitializer
            @safesharp_input_position = internal global i32 0
            @safesharp_input_length = internal global i32 0

            define internal i1 @safesharp_fill_input() {
            entry:
              %position = load i32, ptr @safesharp_input_position
              %length = load i32, ptr @safesharp_input_length
              %available = icmp ult i32 %position, %length
              br i1 %available, label %ready, label %fill
            fill:
              %count = call i64 @read(i32 0, ptr @safesharp_input, i64 4096)
              %any = icmp sgt i64 %count, 0
              br i1 %any, label %filled, label %nothing
            nothing:
              %failed = icmp slt i64 %count, 0
              br i1 %failed, label %error, label %end
            error:
              %code = call i32 @safesharp_error_number()
              %interrupted = icmp eq i32 %code, {{Interrupted}}
              br i1 %interrupted, label %fill, label %unreadable
            unreadable:
              call void @safesharp_fail_{{CannotRead}}(ptr null)
              br label %unreadable
            end:
              ret i1 false
            filled:
              %received = trunc i64 %count to i32
              store i32 %received, ptr @safesharp_input_length
              store i32 0, ptr @safesharp_input_position
              br label %ready
            ready:
              ret i1 true
            }
            """),

        new(COpen, [], "declare i32 @open(ptr, i32, ...)"),
        new(CClose, [], "declare i32 @close(i32)"),
        new(CLock, [], "declare i32 @flock(i32, i32)"),
        new(CTruncate, [], "declare i32 @ftruncate(i32, i64)"),

        // ADR-0036: as FileStream of .NET. A folder can be opened for reading, so a read of nothing tells it apart: EISDIR. Then
        // a shared lock, which only fails if another program has the file for itself. Any other error of the lock is ignored.
        // Only now the file loses what it had; something that has no length, such as a pipe, gives EINVAL, which is ignored too.
        // The handle is one more than the descriptor. Close does nothing for zero.

        // Whoever starts the program can close its standard input, output or error. A new file or socket would take that
        // number, and the program would then write its output into it. So before anything else, main gives each such number a
        // descriptor that can neither read nor write: both fail with EBADF, as for a closed one. Moving the new file to
        // another number instead would leave a moment in which another thread can write into it.
        new(ReserveStandard, [COpen, CClose], $$"""
            @safesharp_root_path = private constant [2 x i8] c"/\00"

            define internal void @safesharp_reserve_standard() {
            entry:
              br label %open
            open:
              %descriptor = call i32 (ptr, i32, ...) @open(ptr @safesharp_root_path, i32 {{OpenNothing}})
              %is_standard = icmp ult i32 %descriptor, 3
              br i1 %is_standard, label %open, label %done
            done:
              %closed = call i32 @close(i32 %descriptor)
              ret void
            }
            """),
        new(OpenFile, [CheckPath, COpen, ReserveStandard, CRead, CLock, CTruncate, CClose, ErrorNumber, IgnoreBrokenPipe], $$"""
            define internal i64 @safesharp_open_file({{ArrayType}} %path, i1 %is_new) {
            entry:
              %nothing = alloca i8
              %name = call ptr @safesharp_check_path({{ArrayType}} %path)
              %flags = select i1 %is_new, i32 {{OpenNew}}, i32 {{OpenExisting}}
              br label %open
            open:
              %descriptor = call i32 (ptr, i32, ...) @open(ptr %name, i32 %flags, i32 {{NewFileMode}})
              %opened = icmp sge i32 %descriptor, 0
              br i1 %opened, label %check, label %not_opened
            not_opened:
              %open_error = call i32 @safesharp_error_number()
              %interrupted = icmp eq i32 %open_error, {{Interrupted}}
              br i1 %interrupted, label %open, label %failed
            check:
              br i1 %is_new, label %lock, label %probe
            probe:
              %probed = call i64 @read(i32 %descriptor, ptr %nothing, i64 0)
              %readable = icmp sge i64 %probed, 0
              br i1 %readable, label %lock, label %unreadable
            unreadable:
              %probe_error = call i32 @safesharp_error_number()
              %folder = icmp eq i32 %probe_error, {{IsFolder}}
              br i1 %folder, label %refused, label %lock
            lock:
              %locked = call i32 @flock(i32 %descriptor, i32 {{SharedLock}})
              %lock_free = icmp eq i32 %locked, 0
              br i1 %lock_free, label %empty, label %not_locked
            not_locked:
              %lock_error = call i32 @safesharp_error_number()
              %taken = icmp eq i32 %lock_error, {{TryAgain}}
              br i1 %taken, label %refused, label %empty
            empty:
              br i1 %is_new, label %truncate, label %done
            truncate:
              %truncated = call i32 @ftruncate(i32 %descriptor, i64 0)
              %truncated_ok = icmp eq i32 %truncated, 0
              br i1 %truncated_ok, label %done, label %not_truncated
            not_truncated:
              %truncate_error = call i32 @safesharp_error_number()
              %no_length = icmp eq i32 %truncate_error, {{InvalidArgument}}
              br i1 %no_length, label %done, label %refused
            refused:
              %refusal = phi i32 [ %probe_error, %unreadable ], [ %lock_error, %not_locked ], [ %truncate_error, %not_truncated ]
              %closed = call i32 @close(i32 %descriptor)
              br label %failed
            failed:
              %code = phi i32 [ %open_error, %not_opened ], [ %refusal, %refused ]
              %wide_code = sext i32 %code to i64
              %result = sub i64 0, %wide_code
              ret i64 %result
            done:
              %wide = sext i32 %descriptor to i64
              %handle = add i64 %wide, 1
              ret i64 %handle
            }
            """),
        new(ReadFile, [CheckSlice, CRead, ErrorNumber], $$"""
            define internal i32 @safesharp_read_file(i64 %handle, {{ArrayType}} %buffer, i32 %start, i32 %count, ptr %at) {
            entry:
              %bytes = extractvalue {{ArrayType}} %buffer, 0
              %length = extractvalue {{ArrayType}} %buffer, 1
              call void @safesharp_check_slice(i32 %length, i32 %start, i32 %count, ptr %at)
              %target = getelementptr i8, ptr %bytes, i32 %start
              %size = zext i32 %count to i64
              %position = sub i64 %handle, 1
              %descriptor = trunc i64 %position to i32
              br label %read
            read:
              %received = call i64 @read(i32 %descriptor, ptr %target, i64 %size)
              %succeeded = icmp sge i64 %received, 0
              br i1 %succeeded, label %done, label %error
            error:
              %code = call i32 @safesharp_error_number()
              %interrupted = icmp eq i32 %code, {{Interrupted}}
              br i1 %interrupted, label %read, label %failed
            failed:
              %negated = sub i32 0, %code
              ret i32 %negated
            done:
              %result = trunc i64 %received to i32
              ret i32 %result
            }
            """),

        // A connection writes less than asked when its time limit has passed, or when the other side has ended it meanwhile.
        // Sending nothing tells the two apart. For a file it fails with ENOTSOCK, and the caller writes the rest, as it does after
        // the most that one call takes.
        new(CSend, [], "declare i64 @send(i32, ptr, i64, i32)"),
        new(WriteFile, [CheckSlice, CWrite, CSend, ErrorNumber], $$"""
            define internal i32 @safesharp_write_file(i64 %handle, {{ArrayType}} %buffer, i32 %start, i32 %count, ptr %at) {
            entry:
              %bytes = extractvalue {{ArrayType}} %buffer, 0
              %length = extractvalue {{ArrayType}} %buffer, 1
              call void @safesharp_check_slice(i32 %length, i32 %start, i32 %count, ptr %at)
              %source = getelementptr i8, ptr %bytes, i32 %start
              %is_large = icmp ugt i32 %count, {{MostWritten}}
              %most = select i1 %is_large, i32 {{MostWritten}}, i32 %count
              %size = zext i32 %most to i64
              %position = sub i64 %handle, 1
              %descriptor = trunc i64 %position to i32
              br label %write
            write:
              %written = call i64 @write(i32 %descriptor, ptr %source, i64 %size)
              %succeeded = icmp sge i64 %written, 0
              br i1 %succeeded, label %written_some, label %error
            error:
              %code = call i32 @safesharp_error_number()
              %interrupted = icmp eq i32 %code, {{Interrupted}}
              br i1 %interrupted, label %write, label %failed
            written_some:
              %is_all = icmp eq i64 %written, %size
              br i1 %is_all, label %done, label %short
            short:
              %sent = call i64 @send(i32 %descriptor, ptr %source, i64 0, i32 {{DoNotWait}})
              %is_open = icmp sge i64 %sent, 0
              br i1 %is_open, label %failed, label %not_sent
            not_sent:
              %send_error = call i32 @safesharp_error_number()
              %is_file = icmp eq i32 %send_error, {{NoSocket}}
              br i1 %is_file, label %done, label %failed
            failed:
              %reason = phi i32 [ %code, %error ], [ {{TryAgain}}, %short ], [ %send_error, %not_sent ]
              %negated = sub i32 0, %reason
              ret i32 %negated
            done:
              %result = trunc i64 %written to i32
              ret i32 %result
            }
            """),

        // Not repeated after EINTR: Linux has closed the descriptor then, and another file could have got its number.
        new(CloseFile, [CClose], """
            define internal void @safesharp_close_file(ptr %resource) {
            entry:
              %missing = icmp eq ptr %resource, null
              br i1 %missing, label %done, label %close
            close:
              %handle = load i64, ptr %resource
              %position = sub i64 %handle, 1
              %descriptor = trunc i64 %position to i32
              %ignored = call i32 @close(i32 %descriptor)
              br label %done
            done:
              ret void
            }
            """),

        new(CPause, [], "declare i32 @pause()"),
        new(WaitForEnd, [CPause], """
            define internal void @safesharp_wait_for_end() {
            entry:
              %ignored = call i32 @pause()
              ret void
            }
            """),

        // ADR-0038. Both kinds of object are valid if all bytes are zero, and glibc needs nothing to end them.
        new(CMutexLock, [], "declare i32 @pthread_mutex_lock(ptr)"),
        new(CMutexUnlock, [], "declare i32 @pthread_mutex_unlock(ptr)"),
        new(CConditionWait, [], "declare i32 @pthread_cond_wait(ptr, ptr)"),
        new(CConditionBroadcast, [], "declare i32 @pthread_cond_broadcast(ptr)"),
        new(LockHandle, [CMutexLock], """
            define internal void @safesharp_lock_handle(ptr %mutex) {
            entry:
              %ignored = call i32 @pthread_mutex_lock(ptr %mutex)
              ret void
            }
            """),
        new(UnlockHandle, [CMutexUnlock], """
            define internal void @safesharp_unlock_handle(ptr %mutex) {
            entry:
              %ignored = call i32 @pthread_mutex_unlock(ptr %mutex)
              ret void
            }
            """),
        // Another thread can only write its own identifier or zero, so what this thread reads tells whether it has the lock itself.
        new(CThisThread, [], "declare i64 @pthread_self()"),
        new(EnterLock, [LockHandle, CThisThread, AlreadyLocked], $$"""
            define internal void @safesharp_enter_lock(ptr %lock, ptr %at) {
            entry:
              %address = getelementptr {{LinuxLock}}, ptr %lock, i32 0, i32 2
              %thread = call i64 @pthread_self()
              %owner = load atomic i64, ptr %address monotonic, align 8
              %again = icmp eq i64 %owner, %thread
              br i1 %again, label %failed, label %enter
            failed:
              call void @safesharp_fail_{{AlreadyLocked}}(ptr %at)
              br label %failed
            enter:
              call void @safesharp_lock_handle(ptr %lock)
              store atomic i64 %thread, ptr %address monotonic, align 8
              ret void
            }
            """),
        new(LeaveLock, [UnlockHandle, CConditionBroadcast], $$"""
            define internal void @safesharp_leave_lock(ptr %lock) {
            entry:
              %address = getelementptr {{LinuxLock}}, ptr %lock, i32 0, i32 2
              store atomic i64 0, ptr %address monotonic, align 8
              %condition = getelementptr {{LinuxLock}}, ptr %lock, i32 0, i32 1
              %ignored = call i32 @pthread_cond_broadcast(ptr %condition)
              call void @safesharp_unlock_handle(ptr %lock)
              ret void
            }
            """),
        new(WaitForChange, [CConditionWait], $$"""
            define internal void @safesharp_wait_for_change(ptr %lock) {
            entry:
              %address = getelementptr {{LinuxLock}}, ptr %lock, i32 0, i32 2
              %thread = load atomic i64, ptr %address monotonic, align 8
              store atomic i64 0, ptr %address monotonic, align 8
              %condition = getelementptr {{LinuxLock}}, ptr %lock, i32 0, i32 1
              %ignored = call i32 @pthread_cond_wait(ptr %condition, ptr %lock)
              store atomic i64 %thread, ptr %address monotonic, align 8
              ret void
            }
            """),
        new(CreateWorker, [CThreads, WorkerNotStarted], $$"""
            define internal void @safesharp_create_worker(ptr %start, ptr %function) {
            entry:
              %options = alloca [4 x i128]
              %handle = getelementptr {{ThreadStart}}, ptr %start, i32 0, i32 2
              %initialized = call i32 @pthread_attr_init(ptr %options)
              %sized = call i32 @pthread_attr_setstacksize(ptr %options, i64 {{WorkerStack}})
              %guarded = call i32 @pthread_attr_setguardsize(ptr %options, i64 {{ThreadGuard}})
              %some = or i32 %initialized, %sized
              %any = or i32 %some, %guarded
              %prepared = icmp eq i32 %any, 0
              br i1 %prepared, label %create, label %failed
            create:
              %created = call i32 @pthread_create(ptr %handle, ptr %options, ptr %function, ptr %start)
              %succeeded = icmp eq i32 %created, 0
              br i1 %succeeded, label %done, label %failed
            failed:
              call void @safesharp_fail_{{WorkerNotStarted}}(ptr null)
              br label %failed
            done:
              ret void
            }
            """),
        new(JoinWorker, [CThreads, WorkerNotStarted], $$"""
            define internal void @safesharp_join_worker(ptr %start) {
            entry:
              %address = getelementptr {{ThreadStart}}, ptr %start, i32 0, i32 2
              %handle = load i64, ptr %address
              %joined = call i32 @pthread_join(i64 %handle, ptr null)
              %succeeded = icmp eq i32 %joined, 0
              br i1 %succeeded, label %done, label %failed
            failed:
              call void @safesharp_fail_{{WorkerNotStarted}}(ptr null)
              br label %failed
            done:
              ret void
            }
            """),
        new(CThreads, [], """
            declare i32 @pthread_attr_init(ptr)
            declare i32 @pthread_attr_setstacksize(ptr, i64)
            declare i32 @pthread_attr_setguardsize(ptr, i64)
            declare i32 @pthread_create(ptr, ptr, ptr, ptr)
            declare i32 @pthread_join(i64, ptr)
            """),

        new(CSocket, [], "declare i32 @socket(i32, i32, i32)"),
        new(CSetOption, [], "declare i32 @setsockopt(i32, i32, i32, ptr, i32)"),
        new(CBind, [], "declare i32 @bind(i32, ptr, i32)"),
        new(CListen, [], "declare i32 @listen(i32, i32)"),
        new(CSocketName, [], "declare i32 @getsockname(i32, ptr, ptr)"),
        new(CAccept, [], "declare i32 @accept4(i32, ptr, ptr, i32)"),
        new(CConnect, [], "declare i32 @connect(i32, ptr, i32)"),
        new(CShutDown, [], "declare i32 @shutdown(i32, i32)"),

        // Sets a number, or a time limit in milliseconds as a struct timeval.
        new(SetOption, [CSetOption], """
            define internal i32 @safesharp_set_option(i32 %socket, i32 %level, i32 %option, i32 %value) {
            entry:
              %number = alloca i32
              store i32 %value, ptr %number
              %result = call i32 @setsockopt(i32 %socket, i32 %level, i32 %option, ptr %number, i32 4)
              ret i32 %result
            }
            """),
        new(SetTimeLimit, [CSetOption], $$"""
            define internal i32 @safesharp_set_time_limit(i32 %socket, i32 %option, i32 %milliseconds) {
            entry:
              %limit = alloca { i64, i64 }
              %seconds = udiv i32 %milliseconds, 1000
              %rest = urem i32 %milliseconds, 1000
              %microseconds = mul i32 %rest, 1000
              %wide_seconds = zext i32 %seconds to i64
              %wide_microseconds = zext i32 %microseconds to i64
              store i64 %wide_seconds, ptr %limit
              %second = getelementptr { i64, i64 }, ptr %limit, i32 0, i32 1
              store i64 %wide_microseconds, ptr %second
              %result = call i32 @setsockopt(i32 %socket, i32 {{SocketLevel}}, i32 %option, ptr %limit, i32 16)
              ret i32 %result
            }
            """),

        // ADR-0037. As .NET, the port can be one that connections used shortly before. The time limit for receiving is the one of
        // accept, too.
        new(Listen, [InternetAddress, SetOption, SetTimeLimit, CSocket, ReserveStandard, CBind, CListen, CClose, ErrorNumber, IgnoreBrokenPipe], $$"""
            define internal i64 @safesharp_listen(i32 %number, i32 %port, i32 %milliseconds) {
            entry:
              %address = alloca {{SocketAddress}}
              call void @safesharp_internet_address(ptr %address, i32 %number, i32 %port)
              %socket = call i32 @socket(i32 {{InternetFamily}}, i32 {{ClosedSocketType}}, i32 {{TcpProtocol}})
              %created = icmp sge i32 %socket, 0
              br i1 %created, label %reuse, label %not_created
            not_created:
              %socket_error = call i32 @safesharp_error_number()
              br label %failed
            reuse:
              %reused = call i32 @safesharp_set_option(i32 %socket, i32 {{SocketLevel}}, i32 {{ReuseAddress}}, i32 1)
              %reuse_set = icmp eq i32 %reused, 0
              br i1 %reuse_set, label %limit, label %refused
            limit:
              %limited = call i32 @safesharp_set_time_limit(i32 %socket, i32 {{ReceiveTimeLimit}}, i32 %milliseconds)
              %limit_set = icmp eq i32 %limited, 0
              br i1 %limit_set, label %bind, label %refused
            bind:
              %bound = call i32 @bind(i32 %socket, ptr %address, i32 16)
              %is_bound = icmp eq i32 %bound, 0
              br i1 %is_bound, label %listen, label %refused
            listen:
              %listening = call i32 @listen(i32 %socket, i32 {{int.MaxValue}})
              %is_listening = icmp eq i32 %listening, 0
              br i1 %is_listening, label %done, label %refused
            refused:
              %refusal = call i32 @safesharp_error_number()
              %closed = call i32 @close(i32 %socket)
              br label %failed
            failed:
              %code = phi i32 [ %socket_error, %not_created ], [ %refusal, %refused ]
              %wide_code = sext i32 %code to i64
              %result = sub i64 0, %wide_code
              ret i64 %result
            done:
              %wide = sext i32 %socket to i64
              %handle = add i64 %wide, 1
              ret i64 %handle
            }
            """),
        new(LocalPort, [SwapPort, CSocketName, ErrorNumber], $$"""
            define internal i64 @safesharp_local_port(i64 %handle) {
            entry:
              %address = alloca {{SocketAddress}}
              %size = alloca i32
              store {{SocketAddress}} zeroinitializer, ptr %address
              store i32 16, ptr %size
              %position = sub i64 %handle, 1
              %socket = trunc i64 %position to i32
              %named = call i32 @getsockname(i32 %socket, ptr %address, ptr %size)
              %succeeded = icmp eq i32 %named, 0
              br i1 %succeeded, label %done, label %failed
            failed:
              %code = call i32 @safesharp_error_number()
              %wide_code = sext i32 %code to i64
              %result = sub i64 0, %wide_code
              ret i64 %result
            done:
              %port_address = getelementptr {{SocketAddress}}, ptr %address, i32 0, i32 1
              %swapped = load i16, ptr %port_address
              %port = call i16 @safesharp_swap_port(i16 %swapped)
              %wide = zext i16 %port to i64
              ret i64 %wide
            }
            """),

        // A connection that has already ended is not one, so this waits for the next.
        new(Accept, [SetOption, SetTimeLimit, CAccept, ReserveStandard, CClose, ErrorNumber, IgnoreBrokenPipe], $$"""
            define internal i64 @safesharp_accept(i64 %handle, i32 %milliseconds) {
            entry:
              %position = sub i64 %handle, 1
              %listener = trunc i64 %position to i32
              br label %accept
            accept:
              %socket = call i32 @accept4(i32 %listener, ptr null, ptr null, i32 {{CloseOnExecute}})
              %accepted = icmp sge i32 %socket, 0
              br i1 %accepted, label %send_at_once, label %error
            error:
              %accept_error = call i32 @safesharp_error_number()
              %interrupted = icmp eq i32 %accept_error, {{Interrupted}}
              %aborted = icmp eq i32 %accept_error, {{ConnectionAborted}}
              %again = or i1 %interrupted, %aborted
              br i1 %again, label %accept, label %failed
            send_at_once:
              %no_delay = call i32 @safesharp_set_option(i32 %socket, i32 {{TcpProtocol}}, i32 {{NoDelay}}, i32 1)
              %no_delay_set = icmp eq i32 %no_delay, 0
              br i1 %no_delay_set, label %receive_limit, label %refused
            receive_limit:
              %receiving = call i32 @safesharp_set_time_limit(i32 %socket, i32 {{ReceiveTimeLimit}}, i32 %milliseconds)
              %receiving_set = icmp eq i32 %receiving, 0
              br i1 %receiving_set, label %send_limit, label %refused
            send_limit:
              %sending = call i32 @safesharp_set_time_limit(i32 %socket, i32 {{SendTimeLimit}}, i32 %milliseconds)
              %sending_set = icmp eq i32 %sending, 0
              br i1 %sending_set, label %done, label %refused
            refused:
              %refusal = call i32 @safesharp_error_number()
              %closed = call i32 @close(i32 %socket)
              br label %failed
            failed:
              %code = phi i32 [ %accept_error, %error ], [ %refusal, %refused ]
              %wide_code = sext i32 %code to i64
              %result = sub i64 0, %wide_code
              ret i64 %result
            done:
              %wide = sext i32 %socket to i64
              %connection = add i64 %wide, 1
              ret i64 %connection
            }
            """),

        // ADR-0057. The time limit for sending is the one of connect, too, which then gives EINPROGRESS. After a signal, the same call
        // goes on waiting for the same connection; the limit starts again.
        new(Connect, [InternetAddress, SetOption, SetTimeLimit, CSocket, CConnect, ReserveStandard, CClose, ErrorNumber, IgnoreBrokenPipe], $$"""
            define internal i64 @safesharp_connect(i32 %number, i32 %port, i32 %milliseconds) {
            entry:
              %address = alloca {{SocketAddress}}
              call void @safesharp_internet_address(ptr %address, i32 %number, i32 %port)
              %socket = call i32 @socket(i32 {{InternetFamily}}, i32 {{ClosedSocketType}}, i32 {{TcpProtocol}})
              %created = icmp sge i32 %socket, 0
              br i1 %created, label %send_at_once, label %not_created
            not_created:
              %socket_error = call i32 @safesharp_error_number()
              br label %failed
            send_at_once:
              %no_delay = call i32 @safesharp_set_option(i32 %socket, i32 {{TcpProtocol}}, i32 {{NoDelay}}, i32 1)
              %no_delay_set = icmp eq i32 %no_delay, 0
              br i1 %no_delay_set, label %receive_limit, label %refused
            receive_limit:
              %receiving = call i32 @safesharp_set_time_limit(i32 %socket, i32 {{ReceiveTimeLimit}}, i32 %milliseconds)
              %receiving_set = icmp eq i32 %receiving, 0
              br i1 %receiving_set, label %send_limit, label %refused
            send_limit:
              %sending = call i32 @safesharp_set_time_limit(i32 %socket, i32 {{SendTimeLimit}}, i32 %milliseconds)
              %sending_set = icmp eq i32 %sending, 0
              br i1 %sending_set, label %connect, label %refused
            connect:
              %connecting = call i32 @connect(i32 %socket, ptr %address, i32 16)
              %is_connected = icmp eq i32 %connecting, 0
              br i1 %is_connected, label %done, label %not_connected
            not_connected:
              %connect_error = call i32 @safesharp_error_number()
              %interrupted = icmp eq i32 %connect_error, {{Interrupted}}
              br i1 %interrupted, label %connect, label %refused
            refused:
              %refusal = call i32 @safesharp_error_number()
              %closed = call i32 @close(i32 %socket)
              br label %failed
            failed:
              %code = phi i32 [ %socket_error, %not_created ], [ %refusal, %refused ]
              %wide_code = sext i32 %code to i64
              %result = sub i64 0, %wide_code
              ret i64 %result
            done:
              %wide = sext i32 %socket to i64
              %connection = add i64 %wide, 1
              ret i64 %connection
            }
            """),
        new(FinishWriting, [CShutDown, ErrorNumber], $$"""
            define internal i64 @safesharp_finish_writing(i64 %handle) {
            entry:
              %position = sub i64 %handle, 1
              %socket = trunc i64 %position to i32
              %stopped = call i32 @shutdown(i32 %socket, i32 {{StopWriting}})
              %succeeded = icmp eq i32 %stopped, 0
              br i1 %succeeded, label %done, label %failed
            failed:
              %code = call i32 @safesharp_error_number()
              %wide_code = sext i32 %code to i64
              %result = sub i64 0, %wide_code
              ret i64 %result
            done:
              ret i64 0
            }
            """),

        Message(ThreadNotStarted, "cannot start the main thread"),

        // The stack of the main thread is what ulimit -s says, often 8 MiB. The program therefore runs on a thread with
        // the stack of Windows, and main waits for it. pthread_attr_t is 56 bytes; [4 x i128] has 64, aligned to 16 by the
        // data layout. pthread_t is an unsigned long. %program stores the status at the address that it is given before it
        // returns; joining the thread makes the store visible here. If any call fails, the program ends with a message;
        // until the thread has started, none of the program's own code has run. pthread_join cannot fail for a thread that
        // was just created.
        // On a thread other than the first, glibc's malloc creates an arena of its own: it maps 128 MiB without access to
        // keep an aligned 64 MiB of it, or else 64 MiB. With the stack of the thread, that needs about 190 MiB of address
        // space. Under a lower RLIMIT_AS it fails, and malloc then maps each object on its own until it runs out. With
        // one arena the thread uses the heap of the first thread, as the program did before it had a thread of its own.
        // An allocator that does not know the option returns 0. That is ignored: the program then runs with the arenas that
        // the allocator has, and may need more address space (ADR-0029, 2.15).
        new(UseOneHeap, [], $$"""
            declare i32 @mallopt(i32, i32)

            define internal void @safesharp_{{UseOneHeap}}() {
            entry:
              %ignored = call i32 @mallopt(i32 {{ArenaLimit}}, i32 1)
              ret void
            }
            """),

        new(RunMainThread, [CThreads, ThreadNotStarted], $$"""
            define internal i32 @safesharp_run_main_thread(ptr %program) {
            entry:
              %options = alloca [4 x i128]
              %thread = alloca i64
              %status = alloca i32
              %initialized = call i32 @pthread_attr_init(ptr %options)
              %initialized_ok = icmp eq i32 %initialized, 0
              br i1 %initialized_ok, label %size, label %failed
            size:
              %sized = call i32 @pthread_attr_setstacksize(ptr %options, i64 {{ThreadStack}})
              %sized_ok = icmp eq i32 %sized, 0
              br i1 %sized_ok, label %guard, label %failed
            guard:
              %guarded = call i32 @pthread_attr_setguardsize(ptr %options, i64 {{ThreadGuard}})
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
              call void @safesharp_fail_{{ThreadNotStarted}}(ptr null)
              br label %failed
            }
            """),
    ];

    /// <summary>What the lock of an object needs, see ADR-0038. All zero is a lock that nobody has.</summary>
    internal static string LockType(NativeTarget target) => target == NativeTarget.WindowsX64 ? WindowsLock : LinuxLock;

    /// <summary>The result of the function that a new thread runs.</summary>
    internal static string ThreadResult(NativeTarget target) => target == NativeTarget.WindowsX64 ? "i32" : "ptr";

    /// <summary>What each thread calls first.</summary>
    internal static string[] ThreadStartFunctions(NativeTarget target) => target == NativeTarget.WindowsX64 ? [KeepStackForOverflow] : [];

    /// <summary>The functions of each target, in the order in which a module contains them.</summary>
    private static IEnumerable<Function> FunctionsOf(NativeTarget target, bool hasThreads)
    {
        var functions = FunctionsOf(target);
        return !hasThreads ? functions : functions.Select(f => f.Name == Fail
            ? WithOneFailure(f)
            : ThreadedFunctions.SingleOrDefault(t => t.Name == f.Name) ?? f);
    }

    /// <summary>The first thread that ends the program writes its message, and all others wait for the end.</summary>
    private static Function WithOneFailure(Function fail)
    {
        const string start = ") noinline {\nentry:\n";
        string text = fail.Text.ReplaceLineEndings("\n");
        int position = text.IndexOf(start, StringComparison.Ordinal);
        if (position < 0 || text.Contains("%entry", StringComparison.Ordinal))
        {
            throw new InvalidOperationException("The function that ends the program has another form.");
        }

        return new Function(Fail, [.. fail.Needs, WaitForEnd], $"@safesharp_is_failing = internal global i32 0\n\n{text[..position]}{start}" + """
              %earlier = atomicrmw xchg ptr @safesharp_is_failing, i32 1 monotonic
              %is_first = icmp eq i32 %earlier, 0
              br i1 %is_first, label %report, label %wait
            wait:
              call void @safesharp_wait_for_end()
              br label %wait
            report:

            """.ReplaceLineEndings("\n") + text[(position + start.Length)..]);
    }

    /// <inheritdoc cref="FunctionsOf(NativeTarget, bool)"/>
    private static IEnumerable<Function> FunctionsOf(NativeTarget target) => target switch
    {
        NativeTarget.WindowsX64 => Functions.Concat(WindowsFunctions),
        NativeTarget.LinuxX64 => Functions.Where(f => !WindowsOnly.Contains(f.Name)).Concat(LinuxFunctions),
        _ => [],
    };

    /// <summary>The names of all runtime functions of a target.</summary>
    internal static IEnumerable<string> Names(NativeTarget target) => FunctionsOf(target).Select(f => f.Name);

    /// <summary>All runtime functions of a target, for the copy of this table in examples/self-hosting/MiddleEnd (ADR-0041).</summary>
    internal static IEnumerable<(string Name, string[] Needs, string Text)> Table(NativeTarget target, bool hasThreads) =>
        FunctionsOf(target, hasThreads).Select(f => (f.Name, f.Needs, f.Text.ReplaceLineEndings("\n")));

    private Function FunctionOf(string name) =>
        FunctionsOf(target, hasThreads).SingleOrDefault(f => f.Name == name)
        ?? throw new ToolchainException($"the native runtime function '{name}' is not implemented for {target.Triple} (ADR-0015)");
}

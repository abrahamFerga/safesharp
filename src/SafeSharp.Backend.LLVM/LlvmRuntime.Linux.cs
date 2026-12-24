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
    public static readonly string[] StartFunctions = [KeepStackForOverflow, SetBinaryMode, IgnoreBrokenPipe, UseOneHeap];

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
        new(Fail, [WriteAll, CExit], $$"""
            define internal void @safesharp_fail(ptr %message, i32 %length) noinline {
            entry:
              %count = zext i32 %length to i64
              %ignored = call i1 @safesharp_write_all(i32 2, ptr %message, i64 %count)
              br label %exit
            exit:
              call void @_exit(i32 {{LlvmEmitter.FailureStatus}})
              br label %exit
            }
            """),
        Message(CannotWrite, "cannot write the output"),
        new(WriteBytes, [WriteAll, CannotWrite], $$"""
            define internal void @safesharp_write_bytes(ptr %bytes, i32 %length) {
            entry:
              %count = zext i32 %length to i64
              %written = call i1 @safesharp_write_all(i32 1, ptr %bytes, i64 %count)
              br i1 %written, label %done, label %failed
            done:
              ret void
            failed:
              call void @safesharp_fail_{{CannotWrite}}()
              br label %failed
            }
            """),

        new(CRandom, [], "declare i64 @getrandom(ptr, i64, i32)"),

        // ADR-0033: the seed of the hashes of strings, taken once. Zero means that there is none yet, so it is never the seed.
        Message(NoRandomBytes, "cannot get random bytes"),
        new(RandomSeed, [CRandom, ErrorNumber, NoRandomBytes], """
            @safesharp_seed = internal global i64 0

            define internal i64 @safesharp_random_seed() {
            entry:
              %known = load i64, ptr @safesharp_seed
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
              store i64 %seed, ptr @safesharp_seed
              ret i64 %seed
            failed:
              call void @safesharp_fail_no_random_bytes()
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
              call void @safesharp_fail_{{CannotRead}}()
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

        new(RunMainThread, [ThreadNotStarted], $$"""
            declare i32 @pthread_attr_init(ptr)
            declare i32 @pthread_attr_setstacksize(ptr, i64)
            declare i32 @pthread_attr_setguardsize(ptr, i64)
            declare i32 @pthread_create(ptr, ptr, ptr, ptr)
            declare i32 @pthread_join(i64, ptr)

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
              call void @safesharp_fail_{{ThreadNotStarted}}()
              br label %failed
            }
            """),
    ];

    /// <summary>The functions of each target, in the order in which a module contains them.</summary>
    private static IEnumerable<Function> FunctionsOf(NativeTarget target) => target switch
    {
        NativeTarget.WindowsX64 => Functions.Concat(WindowsFunctions),
        NativeTarget.LinuxX64 => Functions.Where(f => !WindowsOnly.Contains(f.Name)).Concat(LinuxFunctions),
        _ => [],
    };

    /// <summary>The names of all runtime functions of a target.</summary>
    internal static IEnumerable<string> Names(NativeTarget target) => FunctionsOf(target).Select(f => f.Name);

    private Function FunctionOf(string name) =>
        FunctionsOf(target).SingleOrDefault(f => f.Name == name)
        ?? throw new ToolchainException($"the native runtime function '{name}' is not implemented for {target.Triple} (ADR-0015)");
}

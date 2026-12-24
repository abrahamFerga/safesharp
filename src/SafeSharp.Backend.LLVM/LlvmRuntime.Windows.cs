namespace SafeSharp.Backend.LLVM;

/// <summary>
/// The stack that ADR-0010 keeps for handling its overflow, and the parts of ADR-0019 that only Windows has: what .NET 10
/// does with the standard handles on Windows (<c>GetStandardFile</c> and <c>ConsoleHandleIsWritable</c> in
/// <c>ConsolePal.Windows.cs</c>), and the error codes of the static C runtime, which were measured on Windows.
/// <c>write_bytes</c> and <c>fill_input</c> in LlvmRuntime.cs use them. They belong to the trusted code. Win32 functions
/// use the C calling convention on x64.
/// </summary>
internal sealed partial class LlvmRuntime
{
    /// <summary>Called first by <c>main</c> of every Windows program, see <see cref="StartFunctions"/>.</summary>
    public const string KeepStackForOverflow = "keep_stack_for_overflow";

    /// <summary>
    /// The least that is left of the stack for handling its overflow, in bytes, see ADR-0010. The largest need measured is
    /// 11,704, and two machines of CI may need more than 12,160. Rust's standard library keeps as much as this.
    /// </summary>
    internal const int OverflowStack = 20 * 1024;

    /// <summary><c>STD_INPUT_HANDLE</c>, <c>(DWORD)-10</c>.</summary>
    internal const int StandardInputDevice = -10;

    /// <summary><c>STD_OUTPUT_HANDLE</c>, <c>(DWORD)-11</c>.</summary>
    internal const int StandardOutputDevice = -11;

    /// <summary><c>ERROR_BROKEN_PIPE</c>: the other end of the pipe is closed. .NET ignores it when writing and reads the end.</summary>
    internal const int BrokenPipeError = 109;

    /// <summary><c>ERROR_NO_DATA</c>: the pipe is being closed, or a non-blocking pipe is empty. As <see cref="BrokenPipeError"/>.</summary>
    internal const int NoDataError = 232;

    /// <summary><c>ERROR_PIPE_NOT_CONNECTED</c>: a named pipe was disconnected. .NET ignores it only when writing.</summary>
    internal const int PipeNotConnectedError = 233;

    private const string CStandardHandle = "c_standard_handle";
    private const string CWriteFile = "c_write_file";
    private const string CSystemError = "c_system_error";
    private const string SystemError = "system_error";
    private const string StandardHandle = "standard_handle";
    private const string OutputUsable = "output_usable";
    private const string InputUsable = "input_usable";

    private static readonly Function[] WindowsFunctions =
    [
        // Windows handles the overflow of the stack on what is left of it. Without this call that can be too little, and
        // then an access violation replaces the overflow as the exit status. If the call fails, that stays possible.
        new(KeepStackForOverflow, [], $$"""
            declare i32 @SetThreadStackGuarantee(ptr)

            define internal void @safesharp_keep_stack_for_overflow() {
            entry:
              %size = alloca i32
              store i32 {{OverflowStack}}, ptr %size
              %kept = call i32 @SetThreadStackGuarantee(ptr %size)
              ret void
            }
            """),
        new(CStandardHandle, [], "declare ptr @GetStdHandle(i32)"),
        new(CWriteFile, [], "declare i32 @WriteFile(ptr, ptr, i32, ptr, ptr)"),
        new(CSystemError, [], "declare i32 @_get_doserrno(ptr)"),

        // The error code of the system that the C runtime kept from the call of _write or _read that failed. errno cannot
        // tell a closed pipe: the C runtime maps 232 and 233 to EINVAL. 0 if it cannot be read, which no caller ignores.
        new(SystemError, [CSystemError], """
            define internal i32 @safesharp_system_error() {
            entry:
              %code = alloca i32
              store i32 0, ptr %code
              %status = call i32 @_get_doserrno(ptr %code)
              %value = load i32, ptr %code
              ret i32 %value
            }
            """),

        // The handle of a standard device, or null if there is none: GetStdHandle gives 0 to a process that was started
        // without it, and INVALID_HANDLE_VALUE when it fails.
        new(StandardHandle, [CStandardHandle], """
            define internal ptr @safesharp_standard_handle(i32 %device) {
            entry:
              %handle = call ptr @GetStdHandle(i32 %device)
              %address = ptrtoint ptr %handle to i64
              %invalid = icmp eq i64 %address, -1
              %result = select i1 %invalid, ptr null, ptr %handle
              ret ptr %result
            }
            """),

        // Whether the program writes its output at all. .NET decides it when Console.Out is created, before the first
        // write: without a handle, or if the handle refuses a WriteFile of zero bytes, Console.Out is TextWriter.Null and
        // drops everything. 0: not decided yet; 1: written; 2: dropped. A program cannot change its handles.
        new(OutputUsable, [StandardHandle, CWriteFile], $$"""
            @safesharp_output_state = internal global i32 0

            define internal i1 @safesharp_output_usable() {
            entry:
              %probe = alloca i8
              %count = alloca i32
              %state = load i32, ptr @safesharp_output_state
              %unknown = icmp eq i32 %state, 0
              br i1 %unknown, label %check, label %known
            check:
              %handle = call ptr @safesharp_standard_handle(i32 {{StandardOutputDevice}})
              %missing = icmp eq ptr %handle, null
              br i1 %missing, label %unusable, label %test
            test:
              store i8 65, ptr %probe
              %result = call i32 @WriteFile(ptr %handle, ptr %probe, i32 0, ptr %count, ptr null)
              %succeeded = icmp ne i32 %result, 0
              br i1 %succeeded, label %usable, label %unusable
            usable:
              store i32 1, ptr @safesharp_output_state
              ret i1 true
            unusable:
              store i32 2, ptr @safesharp_output_state
              ret i1 false
            known:
              %ready = icmp eq i32 %state, 1
              ret i1 %ready
            }
            """),

        // Whether the program reads its input at all. Without a handle, .NET reads from Stream.Null: always the end.
        new(InputUsable, [StandardHandle], $$"""
            @safesharp_input_state = internal global i32 0

            define internal i1 @safesharp_input_usable() {
            entry:
              %state = load i32, ptr @safesharp_input_state
              %unknown = icmp eq i32 %state, 0
              br i1 %unknown, label %check, label %known
            check:
              %handle = call ptr @safesharp_standard_handle(i32 {{StandardInputDevice}})
              %present = icmp ne ptr %handle, null
              %next = select i1 %present, i32 1, i32 2
              store i32 %next, ptr @safesharp_input_state
              ret i1 %present
            known:
              %ready = icmp eq i32 %state, 1
              ret i1 %ready
            }
            """),

        Message(CannotWrite, "cannot write the output"),
        new(CRandom, [], "declare i32 @rand_s(ptr)"), // Of the C runtime. Its numbers come from the operating system.

        // ADR-0033: the seed of the hashes of strings, taken once. Zero means that there is none yet, so it is never the seed.
        Message(NoRandomBytes, "cannot get random bytes"),
        new(RandomSeed, [CRandom, NoRandomBytes], """
            @safesharp_seed = internal global i64 0

            define internal i64 @safesharp_random_seed() {
            entry:
              %known = load i64, ptr @safesharp_seed
              %missing = icmp eq i64 %known, 0
              br i1 %missing, label %take, label %done
            done:
              ret i64 %known
            take:
              %lower = alloca i32
              %upper = alloca i32
              %first = call i32 @rand_s(ptr %lower)
              %second = call i32 @rand_s(ptr %upper)
              %errors = or i32 %first, %second
              %complete = icmp eq i32 %errors, 0
              br i1 %complete, label %read, label %failed
            read:
              %low = load i32, ptr %lower
              %high = load i32, ptr %upper
              %wide_low = zext i32 %low to i64
              %wide_high = zext i32 %high to i64
              %shifted = shl i64 %wide_high, 32
              %random = or i64 %shifted, %wide_low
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

        Message(CannotRead, "cannot read the input"),
    ];
}

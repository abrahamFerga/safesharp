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

    /// <summary>
    /// <c>STD_OUTPUT_HANDLE</c>, <c>(DWORD)-11</c>. <c>STD_ERROR_HANDLE</c> is -12, so each is the input less the number of the descriptor.
    /// </summary>
    internal const int StandardOutputDevice = -11;

    /// <summary><c>ERROR_BROKEN_PIPE</c>: the other end of the pipe is closed. .NET ignores it when writing and reads the end.</summary>
    internal const int BrokenPipeError = 109;

    /// <summary><c>ERROR_PATH_NOT_FOUND</c>, also for the root of a drive.</summary>
    internal const int PathNotFoundError = 3;

    /// <summary><c>ERROR_ACCESS_DENIED</c>, also for a folder.</summary>
    internal const int AccessDeniedError = 5;

    /// <summary><c>ERROR_NO_DATA</c>: the pipe is being closed, or a non-blocking pipe is empty. As <see cref="BrokenPipeError"/>.</summary>
    internal const int NoDataError = 232;

    /// <summary><c>ERROR_PIPE_NOT_CONNECTED</c>: a named pipe was disconnected. .NET ignores it only when writing.</summary>
    internal const int PipeNotConnectedError = 233;

    private const string CStandardHandle = "c_standard_handle";
    private const string CWriteFile = "c_write_file";
    private const string CSystemError = "c_system_error";
    private const string CCreateFile = "c_create_file";
    private const string CStartSockets = "c_start_sockets";
    private const string CSleep = "c_sleep";
    private const string CAcquireLock = "c_acquire_lock";
    private const string CReleaseLock = "c_release_lock";
    private const string CConditionSleep = "c_condition_sleep";
    private const string CConditionWake = "c_condition_wake";
    private const string CBeginThread = "c_begin_thread";
    private const string CWaitForObject = "c_wait_for_object";

    /// <summary><c>SRWLOCK</c>, <c>CONDITION_VARIABLE</c> and the identifier of the thread that has the lock, or zero (ADR-0054).</summary>
    internal const string WindowsLock = "{ ptr, ptr, i32 }";

    /// <summary><c>STACK_SIZE_PARAM_IS_A_RESERVATION</c>.</summary>
    internal const int StackIsReserved = 0x10000;
    private const string CSocketError = "c_socket_error";
    private const string CSetBlocking = "c_set_blocking";
    private const string CReceive = "c_receive";
    private const string CSend = "c_send";
    private const string CCloseSocket = "c_close_socket";
    private const string SetNonblocking = "set_nonblocking";
    private const string CSelect = "c_select";
    private const string CGetOption = "c_get_option";

    /// <summary>The start of an <c>fd_set</c> with one socket: <c>select</c> looks at no more than the number says. And <c>timeval</c>.</summary>
    internal const string SocketSet = "{ i32, i64 }";
    internal const string WindowsTimeLimit = "{ i32, i32 }";

    /// <summary><c>SO_ERROR</c>.</summary>
    internal const int WindowsPendingError = 0x1007;

    /// <summary><c>WSAPOLLFD</c>, which ends with four unused bytes, and <c>POLLRDNORM</c>.</summary>
    internal const string SocketPollRequest = "{ i64, i16, i16 }";
    internal const int PollReadable = 0x100;

    /// <summary>Version 2.2, and the size of <c>WSADATA</c>.</summary>
    internal const int SocketVersion = 0x0202;
    internal const int SocketInformationSize = 408;

    /// <summary><c>WSA_FLAG_OVERLAPPED | WSA_FLAG_NO_HANDLE_INHERIT</c>, as .NET.</summary>
    internal const int PrivateSocket = 0x81;

    /// <summary><c>FIONBIO</c>, <c>SOL_SOCKET</c>, <c>SO_RCVTIMEO</c>, <c>SO_SNDTIMEO</c>.</summary>
    internal const int NonblockingCommand = unchecked((int)0x8004667E);
    internal const int WindowsSocketLevel = 0xFFFF;
    internal const int WindowsReceiveTimeLimit = 0x1006;
    internal const int WindowsSendTimeLimit = 0x1005;

    /// <summary><c>WSAEWOULDBLOCK</c>, <c>WSAECONNABORTED</c>, <c>WSAECONNRESET</c>, <c>WSAETIMEDOUT</c>, and one that says nothing, <c>WSAEINVAL</c>.</summary>
    internal const int SocketWouldBlock = 10035;
    internal const int SocketAborted = 10053;
    internal const int SocketReset = 10054;
    internal const int SocketTimedOut = 10060;
    internal const int UnknownSocketError = 10022;
    private const string CReadFile = "c_read_file";
    private const string CCloseHandle = "c_close_handle";
    private const string CFullPath = "c_full_path";
    private const string CLastError = "c_last_error";

    /// <summary><c>GENERIC_READ</c>, <c>GENERIC_WRITE</c>, <c>CREATE_ALWAYS</c>, <c>OPEN_EXISTING</c>, <c>FILE_ATTRIBUTE_NORMAL</c>.</summary>
    internal const int GenericRead = int.MinValue;
    internal const int GenericWrite = 0x40000000;
    internal const int CreateAlways = 2;
    internal const int ExistingFile = 3;
    internal const int NormalFile = 0x80;

    /// <summary><c>FILE_SHARE_READ | FILE_SHARE_WRITE | FILE_SHARE_DELETE</c>.</summary>
    internal const int ShareAll = 7;

    /// <summary>The characters <c>\\?\</c> and <c>\??\</c> in UTF-16, as one number. Windows takes what follows them literally.</summary>
    internal const long ExtendedPrefix = 0x005C_003F_005C_005C;
    internal const long NativePrefix = 0x005C_003F_003F_005C;

    /// <summary>The first and the last of four characters, and both a backslash, as in every prefix such as <c>\\?\</c> and <c>\\.\</c>.</summary>
    internal const long PrefixSeparatorMask = unchecked((long)0xFFFF_0000_0000_FFFF);
    internal const long PrefixSeparators = 0x005C_0000_0000_005C;

    /// <summary>The characters <c>a:\</c> and a zero.</summary>
    internal const long FirstDrive = 0x0000_005C_003A_0061;

    /// <summary>In characters, with the zero at the end. Windows refuses paths of 260 and more, unless a program asks for them.</summary>
    internal const int FullPathSize = 1024;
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
        // write, and the same for Console.Error: without a handle, or if the handle refuses a WriteFile of zero bytes, Console.Out is TextWriter.Null and
        // drops everything. 0: not decided yet; 1: written; 2: dropped. A program cannot change its handles.
        new(OutputUsable, [StandardHandle, CWriteFile], $$"""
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
              %device = sub i32 {{StandardOutputDevice + 1}}, %descriptor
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
            """),

        // ADR-0045: the C runtime changes line ends for the standard error, as the messages of failures need it. Only what Console.Error
        // writes stays as it is. 0x8000 is _O_BINARY, and 0x4000 is _O_TEXT.
        new(SwitchMode, [SetBinaryMode], """
            define internal void @safesharp_switch_mode(i32 %descriptor) {
            entry:
              %is_error = icmp eq i32 %descriptor, 2
              %mode = select i1 %is_error, i32 32768, i32 16384
              %previous = call i32 @_setmode(i32 2, i32 %mode)
              ret void
            }
            """),

        // ADR-0045. Main stores the arguments. The environment is one text for each variable, each with a zero at its end, and then
        // another zero. The program takes one copy and keeps it. If two threads take one at the same time, both use the first.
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
        new(TextUnit, [], """
            define internal i64 @safesharp_text_unit(ptr %text, i32 %position) {
            entry:
              %offset = zext i32 %position to i64
              %address = getelementptr i16, ptr %text, i64 %offset
              %character = load i16, ptr %address
              %wide = zext i16 %character to i64
              %ended = icmp eq i16 %character, 0
              %unit = select i1 %ended, i64 -1, i64 %wide
              ret i64 %unit
            }
            """),
        new(VariableUnit, [TextUnit], """
            declare ptr @GetEnvironmentStringsW()
            declare i32 @FreeEnvironmentStringsW(ptr)
            @safesharp_variables = internal global ptr null

            define internal i64 @safesharp_variable_unit(i32 %entry_index, i32 %position) {
            entry:
              %seen = cmpxchg ptr @safesharp_variables, ptr null, ptr null acquire acquire
              %known = extractvalue { ptr, i1 } %seen, 0
              %is_unknown = icmp eq ptr %known, null
              br i1 %is_unknown, label %take, label %look
            take:
              %copy = call ptr @GetEnvironmentStringsW()
              %failed = icmp eq ptr %copy, null
              br i1 %failed, label %end, label %keep
            keep:
              %exchange = cmpxchg ptr @safesharp_variables, ptr null, ptr %copy acq_rel acquire
              %is_first = extractvalue { ptr, i1 } %exchange, 1
              %earlier = extractvalue { ptr, i1 } %exchange, 0
              br i1 %is_first, label %look, label %free
            free:
              %ignored = call i32 @FreeEnvironmentStringsW(ptr %copy)
              br label %look
            look:
              %variables = phi ptr [ %known, %entry ], [ %copy, %keep ], [ %earlier, %free ]
              %index = zext i32 %entry_index to i64
              %text = getelementptr i16, ptr %variables, i64 %index
              %unit = call i64 @safesharp_text_unit(ptr %text, i32 %position)
              %at_start = icmp eq i32 %position, 0
              %ended = icmp eq i64 %unit, -1
              %no_entry = and i1 %at_start, %ended
              br i1 %no_entry, label %end, label %done
            end:
              ret i64 -2
            done:
              ret i64 %unit
            }
            """),

        // As the system compares names of variables: 2 is CSTR_EQUAL.
        new(AreUnitsEqual, [], """
            declare i32 @CompareStringOrdinal(ptr, i32, ptr, i32, i32)

            define internal i64 @safesharp_are_units_equal(i32 %left, i32 %right) {
            entry:
              %left_place = alloca i16
              %right_place = alloca i16
              %left_character = trunc i32 %left to i16
              %right_character = trunc i32 %right to i16
              store i16 %left_character, ptr %left_place
              store i16 %right_character, ptr %right_place
              %order = call i32 @CompareStringOrdinal(ptr %left_place, i32 1, ptr %right_place, i32 1, i32 1)
              %equal = icmp eq i32 %order, 2
              %wide = zext i1 %equal to i64
              ret i64 %wide
            }
            """),

        // None of these can fail on a system that .NET supports.
        new(TickCount, [], """
            declare i64 @GetTickCount64()

            define internal i64 @safesharp_tick_count() {
            entry:
              %milliseconds = call i64 @GetTickCount64()
              ret i64 %milliseconds
            }
            """),
        new(Timestamp, [], """
            declare i32 @QueryPerformanceCounter(ptr)

            define internal i64 @safesharp_timestamp() {
            entry:
              %place = alloca i64
              store i64 0, ptr %place
              %ignored = call i32 @QueryPerformanceCounter(ptr %place)
              %value = load i64, ptr %place
              ret i64 %value
            }
            """),
        new(TimestampFrequency, [], """
            declare i32 @QueryPerformanceFrequency(ptr)

            define internal i64 @safesharp_timestamp_frequency() {
            entry:
              %place = alloca i64
              store i64 10000000, ptr %place
              %ignored = call i32 @QueryPerformanceFrequency(ptr %place)
              %value = load i64, ptr %place
              ret i64 %value
            }
            """),

        // The processors that the process can use, at most 64: those of its group. At least 1, also if the call fails.
        new(ProcessorCount, [], """
            declare ptr @GetCurrentProcess()
            declare i32 @GetProcessAffinityMask(ptr, ptr, ptr)

            define internal i64 @safesharp_processor_count() {
            entry:
              %own = alloca i64
              %all = alloca i64
              store i64 0, ptr %own
              %process = call ptr @GetCurrentProcess()
              %ignored = call i32 @GetProcessAffinityMask(ptr %process, ptr %own, ptr %all)
              %bits = load i64, ptr %own
              %count = call i64 @llvm.ctpop.i64(i64 %bits)
              %none = icmp eq i64 %count, 0
              %result = select i1 %none, i64 1, i64 %count
              ret i64 %result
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
        // If two threads take one at the same time, both use that of the first.
        Message(NoRandomBytes, "cannot get random bytes"),
        new(RandomSeed, [CRandom, NoRandomBytes], """
            @safesharp_seed = internal global i64 0

            define internal i64 @safesharp_random_seed() {
            entry:
              %known = load atomic i64, ptr @safesharp_seed monotonic, align 8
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

        Message(CannotRead, "cannot read the input"),
        new(CSleep, [], "declare void @Sleep(i32)"),
        new(WaitForEnd, [CSleep], """
            define internal void @safesharp_wait_for_end() {
            entry:
              call void @Sleep(i32 -1)
              ret void
            }
            """),

        // ADR-0038. Both kinds of object are valid if all bytes are zero, and Windows needs nothing to end them.
        new(CAcquireLock, [], "declare void @AcquireSRWLockExclusive(ptr)"),
        new(CReleaseLock, [], "declare void @ReleaseSRWLockExclusive(ptr)"),
        new(CConditionSleep, [], "declare i32 @SleepConditionVariableSRW(ptr, ptr, i32, i32)"),
        new(CConditionWake, [], "declare void @WakeAllConditionVariable(ptr)"),
        new(LockHandle, [CAcquireLock], """
            define internal void @safesharp_lock_handle(ptr %lock) {
            entry:
              call void @AcquireSRWLockExclusive(ptr %lock)
              ret void
            }
            """),
        new(UnlockHandle, [CReleaseLock], """
            define internal void @safesharp_unlock_handle(ptr %lock) {
            entry:
              call void @ReleaseSRWLockExclusive(ptr %lock)
              ret void
            }
            """),
        // Another thread can only write its own identifier or zero, so what this thread reads tells whether it has the lock itself.
        new(CThisThread, [], "declare i32 @GetCurrentThreadId()"),
        new(EnterLock, [LockHandle, CThisThread, AlreadyLocked], $$"""
            define internal void @safesharp_enter_lock(ptr %lock, ptr %at) {
            entry:
              %address = getelementptr {{WindowsLock}}, ptr %lock, i32 0, i32 2
              %thread = call i32 @GetCurrentThreadId()
              %owner = load atomic i32, ptr %address monotonic, align 4
              %again = icmp eq i32 %owner, %thread
              br i1 %again, label %failed, label %enter
            failed:
              call void @safesharp_fail_{{AlreadyLocked}}(ptr %at)
              br label %failed
            enter:
              call void @safesharp_lock_handle(ptr %lock)
              store atomic i32 %thread, ptr %address monotonic, align 4
              ret void
            }
            """),
        new(LeaveLock, [UnlockHandle, CConditionWake], $$"""
            define internal void @safesharp_leave_lock(ptr %lock) {
            entry:
              %address = getelementptr {{WindowsLock}}, ptr %lock, i32 0, i32 2
              store atomic i32 0, ptr %address monotonic, align 4
              %condition = getelementptr {{WindowsLock}}, ptr %lock, i32 0, i32 1
              call void @WakeAllConditionVariable(ptr %condition)
              call void @safesharp_unlock_handle(ptr %lock)
              ret void
            }
            """),
        new(WaitForChange, [CConditionSleep], $$"""
            define internal void @safesharp_wait_for_change(ptr %lock) {
            entry:
              %address = getelementptr {{WindowsLock}}, ptr %lock, i32 0, i32 2
              %thread = load atomic i32, ptr %address monotonic, align 4
              store atomic i32 0, ptr %address monotonic, align 4
              %condition = getelementptr {{WindowsLock}}, ptr %lock, i32 0, i32 1
              %ignored = call i32 @SleepConditionVariableSRW(ptr %condition, ptr %lock, i32 -1, i32 0)
              store atomic i32 %thread, ptr %address monotonic, align 4
              ret void
            }
            """),

        // Of the C runtime, which prepares its own data for the thread. The size is that of the reserved stack, as for the first thread.
        new(CBeginThread, [], "declare i64 @_beginthreadex(ptr, i32, ptr, ptr, i32, ptr)"),
        new(CWaitForObject, [], "declare i32 @WaitForSingleObject(ptr, i32)"),
        new(CreateWorker, [CBeginThread, WorkerNotStarted], $$"""
            define internal void @safesharp_create_worker(ptr %start, ptr %function) {
            entry:
              %address = getelementptr {{ThreadStart}}, ptr %start, i32 0, i32 2
              %handle = call i64 @_beginthreadex(ptr null, i32 {{WorkerStack}}, ptr %function, ptr %start, i32 {{StackIsReserved}}, ptr null)
              store i64 %handle, ptr %address
              %missing = icmp eq i64 %handle, 0
              br i1 %missing, label %failed, label %done
            failed:
              call void @safesharp_fail_{{WorkerNotStarted}}(ptr null)
              br label %failed
            done:
              ret void
            }
            """),
        new(JoinWorker, [CWaitForObject, CCloseHandle, WorkerNotStarted], $$"""
            define internal void @safesharp_join_worker(ptr %start) {
            entry:
              %address = getelementptr {{ThreadStart}}, ptr %start, i32 0, i32 2
              %number = load i64, ptr %address
              %handle = inttoptr i64 %number to ptr
              %waited = call i32 @WaitForSingleObject(ptr %handle, i32 -1)
              %ended = icmp eq i32 %waited, 0
              br i1 %ended, label %close, label %failed
            failed:
              call void @safesharp_fail_{{WorkerNotStarted}}(ptr null)
              br label %failed
            close:
              %closed = call i32 @CloseHandle(ptr %handle)
              ret void
            }
            """),
        new(CStartSockets, [], "declare i32 @WSAStartup(i16, ptr)"),
        new(CSocketError, [], "declare i32 @WSAGetLastError()"),
        new(CSocket, [], "declare i64 @WSASocketW(i32, i32, i32, ptr, i32, i32)"),
        new(CSetOption, [], "declare i32 @setsockopt(i64, i32, i32, ptr, i32)"),
        new(CBind, [], "declare i32 @bind(i64, ptr, i32)"),
        new(CListen, [], "declare i32 @listen(i64, i32)"),
        new(CSocketName, [], "declare i32 @getsockname(i64, ptr, ptr)"),
        new(CAccept, [], "declare i64 @accept(i64, ptr, ptr)"),
        new(CSetBlocking, [], "declare i32 @ioctlsocket(i64, i32, ptr)"),
        new(CPoll, [], "declare i32 @WSAPoll(ptr, i32, i32)"),
        new(CConnect, [], "declare i32 @connect(i64, ptr, i32)"),
        new(CSelect, [], "declare i32 @select(i32, ptr, ptr, ptr, ptr)"),
        new(CGetOption, [], "declare i32 @getsockopt(i64, i32, i32, ptr, ptr)"),
        new(CShutDown, [], "declare i32 @shutdown(i64, i32)"),
        new(CReceive, [], "declare i32 @recv(i64, ptr, i32, i32)"),
        new(CSend, [], "declare i32 @send(i64, ptr, i32, i32)"),
        new(CCloseSocket, [], "declare i32 @closesocket(i64)"),
        new(SetOption, [CSetOption], """
            define internal i32 @safesharp_set_option(i64 %socket, i32 %level, i32 %option, i32 %value) {
            entry:
              %number = alloca i32
              store i32 %value, ptr %number
              %result = call i32 @setsockopt(i64 %socket, i32 %level, i32 %option, ptr %number, i32 4)
              ret i32 %result
            }
            """),
        new(SetNonblocking, [CSetBlocking], $$"""
            define internal i32 @safesharp_set_nonblocking(i64 %socket, i32 %value) {
            entry:
              %number = alloca i32
              store i32 %value, ptr %number
              %result = call i32 @ioctlsocket(i64 %socket, i32 {{NonblockingCommand}}, ptr %number)
              ret i32 %result
            }
            """),

        // ADR-0037. The lowest bit of a handle says that it is a socket. Windows never sets it, and this makes sure. The library of
        // Windows counts how often it was started, so each listener can start it.
        new(Listen, [InternetAddress, SetNonblocking, CStartSockets, CSocket, CBind, CListen, CCloseSocket, CSocketError], $$"""
            define internal i64 @safesharp_listen(i32 %number, i32 %port, i32 %milliseconds) {
            entry:
              %address = alloca {{SocketAddress}}
              %information = alloca [{{SocketInformationSize / 8}} x i64]
              call void @safesharp_internet_address(ptr %address, i32 %number, i32 %port)
              %start_error = call i32 @WSAStartup(i16 {{SocketVersion}}, ptr %information)
              %started = icmp eq i32 %start_error, 0
              br i1 %started, label %create, label %failed
            create:
              %socket = call i64 @WSASocketW(i32 {{InternetFamily}}, i32 {{StreamSocket}}, i32 {{TcpProtocol}}, ptr null, i32 0, i32 {{PrivateSocket}})
              %missing = icmp eq i64 %socket, -1
              br i1 %missing, label %not_created, label %check
            not_created:
              %socket_error = call i32 @WSAGetLastError()
              br label %failed
            check:
              %tag = and i64 %socket, 1
              %has_free_bit = icmp eq i64 %tag, 0
              br i1 %has_free_bit, label %set, label %unusable
            unusable:
              %closed_unusable = call i32 @closesocket(i64 %socket)
              br label %failed
            set:
              %nonblocking = call i32 @safesharp_set_nonblocking(i64 %socket, i32 1)
              %is_nonblocking = icmp eq i32 %nonblocking, 0
              br i1 %is_nonblocking, label %bind, label %refused
            bind:
              %bound = call i32 @bind(i64 %socket, ptr %address, i32 16)
              %is_bound = icmp eq i32 %bound, 0
              br i1 %is_bound, label %listen, label %refused
            listen:
              %listening = call i32 @listen(i64 %socket, i32 {{int.MaxValue}})
              %is_listening = icmp eq i32 %listening, 0
              br i1 %is_listening, label %done, label %refused
            refused:
              %refusal = call i32 @WSAGetLastError()
              %closed = call i32 @closesocket(i64 %socket)
              br label %failed
            failed:
              %code = phi i32 [ %start_error, %entry ], [ %socket_error, %not_created ], [ {{UnknownSocketError}}, %unusable ], [ %refusal, %refused ]
              %wide_code = sext i32 %code to i64
              %result = sub i64 0, %wide_code
              ret i64 %result
            done:
              %handle = add i64 %socket, 1
              ret i64 %handle
            }
            """),
        new(LocalPort, [SwapPort, CSocketName, CSocketError], $$"""
            define internal i64 @safesharp_local_port(i64 %handle) {
            entry:
              %address = alloca {{SocketAddress}}
              %size = alloca i32
              store {{SocketAddress}} zeroinitializer, ptr %address
              store i32 16, ptr %size
              %socket = sub i64 %handle, 1
              %named = call i32 @getsockname(i64 %socket, ptr %address, ptr %size)
              %succeeded = icmp eq i32 %named, 0
              br i1 %succeeded, label %done, label %failed
            failed:
              %code = call i32 @WSAGetLastError()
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

        // Waits for a connection, and tries again if another thread has taken it or it has already ended. The connection inherits that
        // the listener does not block.
        new(Accept, [SetOption, SetNonblocking, CPoll, CAccept, CCloseSocket, CSocketError], $$"""
            define internal i64 @safesharp_accept(i64 %handle, i32 %milliseconds) {
            entry:
              %request = alloca {{SocketPollRequest}}
              %listener = sub i64 %handle, 1
              br label %wait
            wait:
              store {{SocketPollRequest}} { i64 0, i16 {{PollReadable}}, i16 0 }, ptr %request
              store i64 %listener, ptr %request
              %ready = call i32 @WSAPoll(ptr %request, i32 1, i32 %milliseconds)
              %has_result = icmp sgt i32 %ready, 0
              br i1 %has_result, label %accept, label %no_result
            no_result:
              %timed_out = icmp eq i32 %ready, 0
              br i1 %timed_out, label %failed, label %error
            accept:
              %socket = call i64 @accept(i64 %listener, ptr null, ptr null)
              %missing = icmp eq i64 %socket, -1
              br i1 %missing, label %not_accepted, label %check
            not_accepted:
              %accept_error = call i32 @WSAGetLastError()
              switch i32 %accept_error, label %failed [
                i32 {{SocketWouldBlock}}, label %wait
                i32 {{SocketReset}}, label %wait
                i32 {{SocketAborted}}, label %wait
              ]
            error:
              %poll_error = call i32 @WSAGetLastError()
              br label %failed
            check:
              %tag = and i64 %socket, 1
              %has_free_bit = icmp eq i64 %tag, 0
              br i1 %has_free_bit, label %block, label %unusable
            unusable:
              %closed_unusable = call i32 @closesocket(i64 %socket)
              br label %failed
            block:
              %blocking = call i32 @safesharp_set_nonblocking(i64 %socket, i32 0)
              %is_blocking = icmp eq i32 %blocking, 0
              br i1 %is_blocking, label %send_at_once, label %refused
            send_at_once:
              %no_delay = call i32 @safesharp_set_option(i64 %socket, i32 {{TcpProtocol}}, i32 {{NoDelay}}, i32 1)
              %no_delay_set = icmp eq i32 %no_delay, 0
              br i1 %no_delay_set, label %receive_limit, label %refused
            receive_limit:
              %receiving = call i32 @safesharp_set_option(i64 %socket, i32 {{WindowsSocketLevel}}, i32 {{WindowsReceiveTimeLimit}}, i32 %milliseconds)
              %receiving_set = icmp eq i32 %receiving, 0
              br i1 %receiving_set, label %send_limit, label %refused
            send_limit:
              %sending = call i32 @safesharp_set_option(i64 %socket, i32 {{WindowsSocketLevel}}, i32 {{WindowsSendTimeLimit}}, i32 %milliseconds)
              %sending_set = icmp eq i32 %sending, 0
              br i1 %sending_set, label %done, label %refused
            refused:
              %refusal = call i32 @WSAGetLastError()
              %closed = call i32 @closesocket(i64 %socket)
              br label %failed
            failed:
              %code = phi i32 [ {{SocketTimedOut}}, %no_result ], [ %poll_error, %error ], [ %accept_error, %not_accepted ], [ {{UnknownSocketError}}, %unusable ], [ %refusal, %refused ]
              %wide_code = sext i32 %code to i64
              %result = sub i64 0, %wide_code
              ret i64 %result
            done:
              %connection = add i64 %socket, 1
              ret i64 %connection
            }
            """),

        // ADR-0057. connect has no time limit, so it does not block, and select waits for one of two sets: the socket can write, or
        // connecting has failed. WSAPoll does not report the failure before version 2004 of Windows 10. The start is that of a listener,
        // and the end that of accept.
        new(Connect, [InternetAddress, SetOption, SetNonblocking, CStartSockets, CSocket, CConnect, CSelect, CGetOption, CCloseSocket, CSocketError], $$"""
            define internal i64 @safesharp_connect(i32 %number, i32 %port, i32 %milliseconds) {
            entry:
              %address = alloca {{SocketAddress}}
              %information = alloca [{{SocketInformationSize / 8}} x i64]
              %writable = alloca {{SocketSet}}
              %unusual = alloca {{SocketSet}}
              %limit = alloca {{WindowsTimeLimit}}
              %pending = alloca i32
              %size = alloca i32
              call void @safesharp_internet_address(ptr %address, i32 %number, i32 %port)
              %start_error = call i32 @WSAStartup(i16 {{SocketVersion}}, ptr %information)
              %started = icmp eq i32 %start_error, 0
              br i1 %started, label %create, label %failed
            create:
              %socket = call i64 @WSASocketW(i32 {{InternetFamily}}, i32 {{StreamSocket}}, i32 {{TcpProtocol}}, ptr null, i32 0, i32 {{PrivateSocket}})
              %missing = icmp eq i64 %socket, -1
              br i1 %missing, label %not_created, label %check
            not_created:
              %socket_error = call i32 @WSAGetLastError()
              br label %failed
            check:
              %tag = and i64 %socket, 1
              %has_free_bit = icmp eq i64 %tag, 0
              br i1 %has_free_bit, label %set, label %unusable
            unusable:
              %closed_unusable = call i32 @closesocket(i64 %socket)
              br label %failed
            set:
              %nonblocking = call i32 @safesharp_set_nonblocking(i64 %socket, i32 1)
              %is_nonblocking = icmp eq i32 %nonblocking, 0
              br i1 %is_nonblocking, label %connect, label %refused
            connect:
              %connecting = call i32 @connect(i64 %socket, ptr %address, i32 16)
              %is_connected = icmp eq i32 %connecting, 0
              br i1 %is_connected, label %block, label %not_connected
            not_connected:
              %connect_error = call i32 @WSAGetLastError()
              %is_waiting = icmp eq i32 %connect_error, {{SocketWouldBlock}}
              br i1 %is_waiting, label %wait, label %close
            wait:
              %seconds = udiv i32 %milliseconds, 1000
              %rest = urem i32 %milliseconds, 1000
              %microseconds = mul i32 %rest, 1000
              store i32 %seconds, ptr %limit
              %second = getelementptr {{WindowsTimeLimit}}, ptr %limit, i32 0, i32 1
              store i32 %microseconds, ptr %second
              store {{SocketSet}} { i32 1, i64 0 }, ptr %writable
              %writable_socket = getelementptr {{SocketSet}}, ptr %writable, i32 0, i32 1
              store i64 %socket, ptr %writable_socket
              store {{SocketSet}} { i32 1, i64 0 }, ptr %unusual
              %unusual_socket = getelementptr {{SocketSet}}, ptr %unusual, i32 0, i32 1
              store i64 %socket, ptr %unusual_socket
              %ready = call i32 @select(i32 0, ptr null, ptr %writable, ptr %unusual, ptr %limit)
              %has_result = icmp sgt i32 %ready, 0
              br i1 %has_result, label %ask, label %no_result
            no_result:
              %timed_out = icmp eq i32 %ready, 0
              br i1 %timed_out, label %close, label %refused
            ask:
              store i32 4, ptr %size
              store i32 0, ptr %pending
              %asked = call i32 @getsockopt(i64 %socket, i32 {{WindowsSocketLevel}}, i32 {{WindowsPendingError}}, ptr %pending, ptr %size)
              %is_answered = icmp eq i32 %asked, 0
              br i1 %is_answered, label %judge, label %refused
            judge:
              %pending_error = load i32, ptr %pending
              %has_no_error = icmp eq i32 %pending_error, 0
              br i1 %has_no_error, label %confirm, label %close
            confirm:
              %writable_count = load i32, ptr %writable
              %can_write = icmp eq i32 %writable_count, 1
              br i1 %can_write, label %block, label %close
            block:
              %blocking = call i32 @safesharp_set_nonblocking(i64 %socket, i32 0)
              %is_blocking = icmp eq i32 %blocking, 0
              br i1 %is_blocking, label %send_at_once, label %refused
            send_at_once:
              %no_delay = call i32 @safesharp_set_option(i64 %socket, i32 {{TcpProtocol}}, i32 {{NoDelay}}, i32 1)
              %no_delay_set = icmp eq i32 %no_delay, 0
              br i1 %no_delay_set, label %receive_limit, label %refused
            receive_limit:
              %receiving = call i32 @safesharp_set_option(i64 %socket, i32 {{WindowsSocketLevel}}, i32 {{WindowsReceiveTimeLimit}}, i32 %milliseconds)
              %receiving_set = icmp eq i32 %receiving, 0
              br i1 %receiving_set, label %send_limit, label %refused
            send_limit:
              %sending = call i32 @safesharp_set_option(i64 %socket, i32 {{WindowsSocketLevel}}, i32 {{WindowsSendTimeLimit}}, i32 %milliseconds)
              %sending_set = icmp eq i32 %sending, 0
              br i1 %sending_set, label %done, label %refused
            refused:
              %refusal = call i32 @WSAGetLastError()
              br label %close
            close:
              %reason = phi i32 [ %connect_error, %not_connected ], [ {{SocketTimedOut}}, %no_result ], [ %pending_error, %judge ], [ {{UnknownSocketError}}, %confirm ], [ %refusal, %refused ]
              %closed = call i32 @closesocket(i64 %socket)
              br label %failed
            failed:
              %code = phi i32 [ %start_error, %entry ], [ %socket_error, %not_created ], [ {{UnknownSocketError}}, %unusable ], [ %reason, %close ]
              %wide_code = sext i32 %code to i64
              %result = sub i64 0, %wide_code
              ret i64 %result
            done:
              %connection = add i64 %socket, 1
              ret i64 %connection
            }
            """),
        new(FinishWriting, [CShutDown, CSocketError], $$"""
            define internal i64 @safesharp_finish_writing(i64 %handle) {
            entry:
              %socket = sub i64 %handle, 1
              %stopped = call i32 @shutdown(i64 %socket, i32 {{StopWriting}})
              %succeeded = icmp eq i32 %stopped, 0
              br i1 %succeeded, label %done, label %failed
            failed:
              %code = call i32 @WSAGetLastError()
              %wide_code = sext i32 %code to i64
              %result = sub i64 0, %wide_code
              ret i64 %result
            done:
              ret i64 0
            }
            """),
        new(CCreateFile, [], "declare ptr @CreateFileW(ptr, i32, i32, ptr, i32, i32, ptr)"),
        new(CReadFile, [], "declare i32 @ReadFile(ptr, ptr, i32, ptr, ptr)"),
        new(CCloseHandle, [], "declare i32 @CloseHandle(ptr)"),
        new(CLastError, [], "declare i32 @GetLastError()"),

        // ADR-0036: as FileStream of .NET with FileShare.ReadWrite | FileShare.Delete. Like .NET, it opens the full path, because the
        // error of Windows depends on how a path is written: for a folder, "folder/" is ERROR_ACCESS_DENIED and "C:\folder\" is
        // ERROR_PATH_NOT_FOUND. .NET leaves a path with one of the two literal prefixes as it is, and so does this. A path whose full
        // path does not fit is opened as it is written; Windows counts before it removes "." and "..".
        // The root of a drive is ERROR_PATH_NOT_FOUND too, which .NET corrects: three characters, or seven with a prefix such as
        // "\\?\" or "\\.\". Such a path ends with a letter, a colon, a backslash and the zero. With the bit that makes a letter small, that
        // is one of 26 numbers. "1:\" is no drive.
        // An array of bytes can start anywhere, so four characters are read as a packed structure, which assumes no alignment.
        // No valid handle is zero or negative.
        new(CFullPath, [], "declare i32 @GetFullPathNameW(ptr, i32, ptr, ptr)"),
        new(OpenFile, [CheckPath, CCreateFile, CFullPath, CLastError], $$"""
            define internal i64 @safesharp_open_file({{ArrayType}} %path, i1 %is_new) {
            entry:
              %full = alloca [{{FullPathSize}} x i16]
              %name = call ptr @safesharp_check_path({{ArrayType}} %path)
              %size = extractvalue {{ArrayType}} %path, 1
              %has_prefix = icmp sge i32 %size, 8
              br i1 %has_prefix, label %look, label %expand
            look:
              %start = load <{ i64 }>, ptr %name
              %prefix = extractvalue <{ i64 }> %start, 0
              %is_extended = icmp eq i64 %prefix, {{ExtendedPrefix}}
              %is_native = icmp eq i64 %prefix, {{NativePrefix}}
              %is_literal = or i1 %is_extended, %is_native
              %characters = lshr i32 %size, 1
              %literal_length = sub i32 %characters, 1
              br i1 %is_literal, label %open, label %expand
            expand:
              %length = call i32 @GetFullPathNameW(ptr %name, i32 {{FullPathSize}}, ptr %full, ptr null)
              %last = sub i32 %length, 1
              %fits = icmp ult i32 %last, {{FullPathSize - 1}}
              %expanded = select i1 %fits, ptr %full, ptr %name
              br label %open
            open:
              %target = phi ptr [ %name, %look ], [ %expanded, %expand ]
              %target_length = phi i32 [ %literal_length, %look ], [ %length, %expand ]
              %access = select i1 %is_new, i32 {{GenericWrite}}, i32 {{GenericRead}}
              %disposition = select i1 %is_new, i32 {{CreateAlways}}, i32 {{ExistingFile}}
              %handle = call ptr @CreateFileW(ptr %target, i32 %access, i32 {{ShareAll}}, ptr null, i32 %disposition, i32 {{NormalFile}}, ptr null)
              %address = ptrtoint ptr %handle to i64
              %opened = icmp sgt i64 %address, 0
              br i1 %opened, label %done, label %failed
            done:
              ret i64 %address
            failed:
              %code = call i32 @GetLastError()
              %no_path = icmp eq i32 %code, {{PathNotFoundError}}
              %has_drive_length = icmp eq i32 %target_length, 3
              %has_prefixed_length = icmp eq i32 %target_length, 7
              %has_root_length = or i1 %has_drive_length, %has_prefixed_length
              %can_be_root = and i1 %no_path, %has_root_length
              br i1 %can_be_root, label %check_root, label %refused
            check_root:
              %first = load <{ i64 }>, ptr %target
              %first_characters = extractvalue <{ i64 }> %first, 0
              %separators = and i64 %first_characters, {{PrefixSeparatorMask}}
              %is_prefixed = icmp eq i64 %separators, {{PrefixSeparators}}
              %is_complete = or i1 %has_drive_length, %is_prefixed
              %drive_index = sub i32 %target_length, 3
              %drive_address = getelementptr i16, ptr %target, i32 %drive_index
              %drive = load <{ i64 }>, ptr %drive_address
              %drive_characters = extractvalue <{ i64 }> %drive, 0
              %small = or i64 %drive_characters, 32
              %letter = sub i64 %small, {{FirstDrive}}
              %is_drive = icmp ult i64 %letter, 26
              %is_root = and i1 %is_complete, %is_drive
              %meaning = select i1 %is_root, i32 {{AccessDeniedError}}, i32 %code
              br label %refused
            refused:
              %error = phi i32 [ %code, %failed ], [ %meaning, %check_root ]
              %wide = zext i32 %error to i64
              %result = sub i64 0, %wide
              ret i64 %result
            }
            """),

        // A pipe whose other end is closed is at its end, and what is written into it is lost, as on .NET.
        new(ReadFile, [CheckSlice, CReadFile, CLastError, CReceive, CSocketError], $$"""
            define internal i32 @safesharp_read_file(i64 %handle, {{ArrayType}} %buffer, i32 %start, i32 %count, ptr %at) {
            entry:
              %received = alloca i32
              store i32 0, ptr %received
              %bytes = extractvalue {{ArrayType}} %buffer, 0
              %length = extractvalue {{ArrayType}} %buffer, 1
              call void @safesharp_check_slice(i32 %length, i32 %start, i32 %count, ptr %at)
              %target = getelementptr i8, ptr %bytes, i32 %start
              %tag = and i64 %handle, 1
              %is_socket = icmp eq i64 %tag, 1
              br i1 %is_socket, label %receive, label %read
            receive:
              %socket = sub i64 %handle, 1
              %size = call i32 @recv(i64 %socket, ptr %target, i32 %count, i32 0)
              %has_received = icmp sge i32 %size, 0
              br i1 %has_received, label %received_some, label %not_received
            received_some:
              ret i32 %size
            not_received:
              %socket_code = call i32 @WSAGetLastError()
              %negated_socket_code = sub i32 0, %socket_code
              ret i32 %negated_socket_code
            read:
              %file = inttoptr i64 %handle to ptr
              %succeeded = call i32 @ReadFile(ptr %file, ptr %target, i32 %count, ptr %received, ptr null)
              %failed = icmp eq i32 %succeeded, 0
              br i1 %failed, label %error, label %done
            error:
              %code = call i32 @GetLastError()
              %broken = icmp eq i32 %code, {{BrokenPipeError}}
              %disconnected = icmp eq i32 %code, {{PipeNotConnectedError}}
              %ended = or i1 %broken, %disconnected
              br i1 %ended, label %end, label %refused
            refused:
              %negated = sub i32 0, %code
              ret i32 %negated
            end:
              ret i32 0
            done:
              %result = load i32, ptr %received
              ret i32 %result
            }
            """),
        new(WriteFile, [CheckSlice, CWriteFile, CLastError, CSend, CSocketError], $$"""
            define internal i32 @safesharp_write_file(i64 %handle, {{ArrayType}} %buffer, i32 %start, i32 %count, ptr %at) {
            entry:
              %written = alloca i32
              store i32 0, ptr %written
              %bytes = extractvalue {{ArrayType}} %buffer, 0
              %length = extractvalue {{ArrayType}} %buffer, 1
              call void @safesharp_check_slice(i32 %length, i32 %start, i32 %count, ptr %at)
              %source = getelementptr i8, ptr %bytes, i32 %start
              %tag = and i64 %handle, 1
              %is_socket = icmp eq i64 %tag, 1
              br i1 %is_socket, label %send, label %write
            send:
              %socket = sub i64 %handle, 1
              %size = call i32 @send(i64 %socket, ptr %source, i32 %count, i32 0)
              %has_sent = icmp sge i32 %size, 0
              br i1 %has_sent, label %sent, label %not_sent
            sent:
              ret i32 %size
            not_sent:
              %socket_code = call i32 @WSAGetLastError()
              %negated_socket_code = sub i32 0, %socket_code
              ret i32 %negated_socket_code
            write:
              %file = inttoptr i64 %handle to ptr
              %succeeded = call i32 @WriteFile(ptr %file, ptr %source, i32 %count, ptr %written, ptr null)
              %failed = icmp eq i32 %succeeded, 0
              br i1 %failed, label %error, label %done
            error:
              %code = call i32 @GetLastError()
              %has_no_reader = icmp eq i32 %code, {{NoDataError}}
              %negated = sub i32 0, %code
              %outcome = select i1 %has_no_reader, i32 %count, i32 %negated
              ret i32 %outcome
            done:
              %result = load i32, ptr %written
              ret i32 %result
            }
            """),
        new(CloseFile, [CCloseHandle, CCloseSocket], """
            define internal void @safesharp_close_file(ptr %resource) {
            entry:
              %missing = icmp eq ptr %resource, null
              br i1 %missing, label %done, label %close
            close:
              %handle = load i64, ptr %resource
              %tag = and i64 %handle, 1
              %is_socket = icmp eq i64 %tag, 1
              br i1 %is_socket, label %close_socket, label %close_file
            close_socket:
              %socket = sub i64 %handle, 1
              %ignored_too = call i32 @closesocket(i64 %socket)
              br label %done
            close_file:
              %file = inttoptr i64 %handle to ptr
              %ignored = call i32 @CloseHandle(ptr %file)
              br label %done
            done:
              ret void
            }
            """),
    ];
}

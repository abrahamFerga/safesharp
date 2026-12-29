using System.Text;
using SafeSharp.IR;

namespace SafeSharp.Backend.LLVM;

/// <summary>
/// The runtime functions of native programs, as LLVM IR on top of the C runtime. A module only gets the ones that it
/// uses. They belong to the trusted code, because no analysis checks them.
/// </summary>
/// <param name="target">
/// The functions below call the C runtime of Windows. Those that do so directly have counterparts for glibc in
/// LlvmRuntime.Linux.cs (ADR-0015).
/// </param>
/// <param name="hasThreads">Whether the program can start threads. Others do not pay for them.</param>
internal sealed partial class LlvmRuntime(NativeTarget target, bool hasThreads = false)
{
    /// <summary>The address of the elements and their number. The length is not in memory, so no store can change it.</summary>
    public const string ArrayType = "{ ptr, i32 }";

    /// <summary>
    /// The address of the UTF-16 characters and their number. The 8 bytes in front of the characters hold the number of shares,
    /// see <see cref="ShareText"/>.
    /// </summary>
    public const string StringType = ArrayType;

    /// <summary>The count of a string and its characters.</summary>
    public static string TextBlock(int length) => $"{{ i64, [{length} x i16] }}";

    public const string Allocate = "allocate";
    public const string AllocateArray = "allocate_array";
    public const string AllocateTexts = "allocate_texts";
    public const string Free = "free";
    public const string CheckIndex = "check_index";
    public const string CheckAsserted = "check_asserted";
    public const string CheckProven = "check_proven";
    public const string IsClass = "is_class";
    public const string CheckClass = "check_class";
    public const string UnexpectedClass = "unexpected_class";
    public const string CheckDivisor = "check_divisor";
    public const string CheckDivision32 = "check_division_32";
    public const string CheckDivision64 = "check_division_64";
    public const string ShareText = "share_text";
    public const string ReleaseText = "release_text";
    public const string ShareObject = "share_object";
    public const string ReleaseObject = "release_object";
    public const string CreateText = "create_text";
    public const string CheckSlice = "check_slice";
    public const string RepeatCharacter = "repeat_character";
    public const string AppendCharacters = "append_characters";
    public const string AppendBool = "append_bool";
    public const string MeasureInteger = "measure_integer";
    public const string AppendInteger = "append_integer";
    public const string AreEqual = "are_equal";
    public const string WriteText = "write_text";
    public const string WriteCharacter = "write_character";
    public const string WriteBool = "write_bool";
    public const string FlushOutput = "flush_output";
    public const string WriteSigned = "write_signed";
    public const string WriteUnsigned = "write_unsigned";
    public const string ReadInput = "read_input";
    public const string PeekInput = "peek_input";
    public const string RandomSeed = "random_seed";
    public const string OpenFile = "open_file";
    public const string ReadFile = "read_file";
    public const string WriteFile = "write_file";
    public const string CloseFile = "close_file";
    public const string RunThreads = "run_threads";
    public const string StartThread = "start_thread";
    public const string JoinThread = "join_thread";
    public const string EnterLock = "enter_lock";
    public const string LeaveLock = "leave_lock";
    public const string WaitForChange = "wait_for_change";
    public const string LockOutput = "lock_output";
    public const string UnlockOutput = "unlock_output";
    public const string LockInput = "lock_input";
    public const string UnlockInput = "unlock_input";

    /// <summary>What a new thread gets: what all of them share, the number of the thread, and a place for its handle.</summary>
    internal const string ThreadStart = "{ ptr, i32, i64 }";

    /// <summary>The stack of each thread that a program starts, see ADR-0038.</summary>
    internal const int WorkerStack = 16 * 1024 * 1024;
    private const string AlreadyLocked = "already_locked";
    private const string WorkerNotStarted = "worker_not_started";
    private const string CreateWorker = "create_worker";
    private const string JoinWorker = "join_worker";
    private const string WaitForEnd = "wait_for_end";
    private const string LockHandle = "lock_handle";
    private const string UnlockHandle = "unlock_handle";
    public const string Listen = "listen";
    public const string LocalPort = "local_port";
    public const string Accept = "accept";
    public const string Connect = "connect";
    public const string FinishWriting = "finish_writing";
    private const string CConnect = "c_connect";
    private const string CShutDown = "c_shut_down";

    /// <summary><c>SHUT_WR</c> of Linux and <c>SD_SEND</c> of Windows.</summary>
    internal const int StopWriting = 1;

    /// <summary><c>struct sockaddr_in</c>: family, port and address in the byte order of the network, and eight bytes of zero.</summary>
    internal const string SocketAddress = "{ i16, i16, i32, i64 }";

    /// <summary><c>AF_INET</c>, <c>SOCK_STREAM</c>, <c>IPPROTO_TCP</c>, <c>TCP_NODELAY</c>: the same on both systems.</summary>
    internal const int InternetFamily = 2;
    internal const int StreamSocket = 1;
    internal const int TcpProtocol = 6;
    internal const int NoDelay = 1;
    private const string SwapPort = "swap_port";
    private const string InternetAddress = "internet_address";
    private const string CheckPath = "check_path";
    private const string InvalidPath = "invalid_path";
    private const string CRandom = "c_random";
    private const string NoRandomBytes = "no_random_bytes";
    private const string SwitchMode = "switch_mode";
    private const string CopyBytes = "copy_bytes";
    private const string AddPlace = "add_place";
    public const string CheckOverflow = "check_overflow";
    public const string SwitchOutput = "switch_output";
    public const string ArgumentCount = "argument_count";
    public const string ArgumentUnit = "argument_unit";
    public const string VariableUnit = "variable_unit";
    public const string AreUnitsEqual = "are_units_equal";
    public const string Exit = "exit";
    public const string TickCount = "tick_count";
    public const string Timestamp = "timestamp";
    public const string TimestampFrequency = "timestamp_frequency";
    public const string ProcessorCount = "processor_count";

    /// <summary>What <c>main</c> stores for <see cref="ArgumentCount"/> and <see cref="ArgumentUnit"/>.</summary>
    public const string Arguments = "arguments";

    private const string MessageStart = MirSourceFile.MessageStart;

    /// <summary>The bytes of a place, which has at most 300 with the number of the line, and of the longest message with it.</summary>
    private const int FailureSize = 512;

    /// <summary>The type of a place: the number of its bytes, and the bytes.</summary>
    public static string PlaceBlock(int length) => $"{{ i32, [{length} x i8] }}";

    public const string SetBinaryMode = "set_binary_mode";

    private const string CAllocate = "c_allocate";
    private const string CWrite = "c_write";
    private const string CRead = "c_read";
    private const string CExit = "c_exit";
    private const string Fail = "fail";
    private const string WriteBytes = "write_bytes";
    private const string EncodeCharacter = "encode_character";
    private const string WriteAscii = "write_ascii";
    private const string ReserveOutput = "reserve_output";
    private const string FillInput = "fill_input";

    /// <summary>The largest length that .NET supports for an array.</summary>
    private const int MaxArrayLength = 0x7FFF_FFC7;

    /// <summary>The bytes that the program writes at once.</summary>
    private const int OutputSize = 4096;

    /// <summary>The number of characters of the longest string of .NET.</summary>
    private const int MaxTextLength = 0x3FFF_FFDF;

    private static readonly Function[] Functions =
    [
        // calloc provides the zero initialization of C#.
        new(CAllocate, [], "declare ptr @calloc(i64, i64)"),
        new(Free, [], "declare void @free(ptr)"),
        new(CWrite, [], "declare i32 @_write(i32, ptr, i32)"),
        new(CRead, [], "declare i32 @_read(i32, ptr, i32)"),
        new(CExit, [], "declare void @_exit(i32)"),

        // 0x8000 is _O_BINARY. Otherwise the C runtime changes line ends, which .NET does not.
        new(SetBinaryMode, [], """
            declare i32 @_setmode(i32, i32)

            define internal void @safesharp_set_binary_mode() {
            entry:
              %input = call i32 @_setmode(i32 0, i32 32768)
              %output = call i32 @_setmode(i32 1, i32 32768)
              ret void
            }
            """),

        // ADR-0046: puts the place between "safesharp: " and the rest of the message, so that one call writes all of it. No place is
        // longer than the verifier allows, and the messages are those of this table, so both fit.
        new(CopyBytes, [], """
            define internal void @safesharp_copy_bytes(ptr %target, ptr %source, i32 %count) {
            entry:
              br label %next
            next:
              %index = phi i32 [ 0, %entry ], [ %following, %copy ]
              %done = icmp eq i32 %index, %count
              br i1 %done, label %finish, label %copy
            copy:
              %from = getelementptr i8, ptr %source, i32 %index
              %to = getelementptr i8, ptr %target, i32 %index
              %byte = load i8, ptr %from
              store i8 %byte, ptr %to
              %following = add i32 %index, 1
              br label %next
            finish:
              ret void
            }
            """),
        new(AddPlace, [CopyBytes], $$"""
            define internal i32 @safesharp_add_place(ptr %buffer, ptr %message, i32 %length, ptr %at) {
            entry:
              %unknown = icmp eq ptr %at, null
              br i1 %unknown, label %plain, label %placed
            plain:
              call void @safesharp_copy_bytes(ptr %buffer, ptr %message, i32 %length)
              ret i32 %length
            placed:
              %size = load i32, ptr %at
              %place = getelementptr {{PlaceBlock(0)}}, ptr %at, i32 0, i32 1
              call void @safesharp_copy_bytes(ptr %buffer, ptr %message, i32 {{MessageStart.Length}})
              %middle = getelementptr i8, ptr %buffer, i32 {{MessageStart.Length}}
              call void @safesharp_copy_bytes(ptr %middle, ptr %place, i32 %size)
              %end = getelementptr i8, ptr %middle, i32 %size
              %rest = getelementptr i8, ptr %message, i32 {{MessageStart.Length}}
              %rest_length = sub i32 %length, {{MessageStart.Length}}
              call void @safesharp_copy_bytes(ptr %end, ptr %rest, i32 %rest_length)
              %total = add i32 %length, %size
              ret i32 %total
            }
            """),

        // The loop keeps the block terminated without assuming that _exit does not return. The same holds for the
        // callers of this function. Not inlined for the reason given for Linux.
        new(Fail, [CWrite, CExit, AddPlace], $$"""
            define internal void @safesharp_fail(ptr %message, i32 %length, ptr %at) noinline {
            entry:
              %buffer = alloca [{{FailureSize}} x i8]
              %size = call i32 @safesharp_add_place(ptr %buffer, ptr %message, i32 %length, ptr %at)
              %written = call i32 @_write(i32 2, ptr %buffer, i32 %size)
              br label %exit
            exit:
              call void @_exit(i32 {{LlvmEmitter.FailureStatus}})
              br label %exit
            }
            """),
        Message("out_of_memory", "out of memory"),
        Message("negative_length", "negative array length"),
        Message("index_out_of_range", "index out of range"),
        Message("null_reference", "null reference"),
        Message("unexpected_null", "unexpected null; this is a bug of SafeSharp"),
        Message(UnexpectedClass, "unexpected class; this is a bug of SafeSharp"),
        Message("division_by_zero", "division by zero"),
        Message("arithmetic_overflow", "arithmetic overflow"),
        Message("argument_out_of_range", "argument out of range"),
        Message("invalid_argument", "invalid argument"),
        Message("empty_collection", "empty collection"),
        Message("key_not_found", "key not found"),
        Message("not_a_number", "not a number"),
        Message("no_result_value", "result has no value"),
        Message("no_result_error", "result has no error"),
        Message("no_option_value", "option has no value"),
        Message("unmatched_value", "unmatched value"),
        Message("invalid_format", "invalid format"),

        // ADR-0046: a throw has written its message already.
        new("thrown", [Fail], """
            define internal void @safesharp_fail_thrown(ptr %at) {
            entry:
              call void @safesharp_fail(ptr null, i32 0, ptr null)
              ret void
            }
            """),

        // ADR-0038: starts all threads and then waits for each. The slots stay where they are until the last one has ended.
        Message(WorkerNotStarted, "cannot start a thread"),
        Message(AlreadyLocked, "this thread has already locked the object"),
        new(RunThreads, [Allocate, Free, CreateWorker, JoinWorker, "argument_out_of_range"], $$"""
            define internal void @safesharp_run_threads(i32 %count, ptr %function, ptr %shared, ptr %at) {
            entry:
              %negative = icmp slt i32 %count, 0
              br i1 %negative, label %invalid, label %check
            invalid:
              call void @safesharp_fail_argument_out_of_range(ptr %at)
              br label %invalid
            check:
              %none = icmp eq i32 %count, 0
              br i1 %none, label %done, label %allocate
            allocate:
              %wide = zext i32 %count to i64
              %size = mul i64 %wide, ptrtoint (ptr getelementptr ({{ThreadStart}}, ptr null, i32 1) to i64)
              %starts = call ptr @safesharp_allocate(i64 %size)
              br label %start
            start:
              %number = phi i32 [ 0, %allocate ], [ %next, %start ]
              %created = getelementptr {{ThreadStart}}, ptr %starts, i32 %number
              %number_address = getelementptr {{ThreadStart}}, ptr %created, i32 0, i32 1
              store ptr %shared, ptr %created
              store i32 %number, ptr %number_address
              call void @safesharp_create_worker(ptr %created, ptr %function)
              %next = add i32 %number, 1
              %all_created = icmp eq i32 %next, %count
              br i1 %all_created, label %join, label %start
            join:
              %position = phi i32 [ 0, %start ], [ %following, %join ]
              %joined = getelementptr {{ThreadStart}}, ptr %starts, i32 %position
              call void @safesharp_join_worker(ptr %joined)
              %following = add i32 %position, 1
              %all_joined = icmp eq i32 %following, %count
              br i1 %all_joined, label %free, label %join
            free:
              call void @free(ptr %starts)
              br label %done
            done:
              ret void
            }
            """),

        // ADR-0056: one thread that outlives the call. Its handle is the address of its start, which stays until the thread is joined. The
        // thread itself only reads the object there.
        new(StartThread, [Allocate, CreateWorker], $$"""
            define internal i64 @safesharp_start_thread(ptr %function, ptr %object) {
            entry:
              %start = call ptr @safesharp_allocate(i64 ptrtoint (ptr getelementptr ({{ThreadStart}}, ptr null, i32 1) to i64))
              store ptr %object, ptr %start
              call void @safesharp_create_worker(ptr %start, ptr %function)
              %handle = ptrtoint ptr %start to i64
              ret i64 %handle
            }
            """),
        new(JoinThread, [Free, JoinWorker], """
            define internal void @safesharp_join_thread(ptr %resource) {
            entry:
              %missing = icmp eq ptr %resource, null
              br i1 %missing, label %done, label %join
            join:
              %handle = load i64, ptr %resource
              %start = inttoptr i64 %handle to ptr
              call void @safesharp_join_worker(ptr %start)
              call void @free(ptr %start)
              br label %done
            done:
              ret void
            }
            """),

        // One call of Console at a time.
        .. new[] { (LockOutput, UnlockOutput, "output"), (LockInput, UnlockInput, "input") }.SelectMany(l => new Function[]
        {
            new(l.Item1, [LockHandle, UnlockHandle], $$"""
                @safesharp_{{l.Item3}}_lock = internal global [5 x i64] zeroinitializer

                define internal void @safesharp_{{l.Item1}}() {
                entry:
                  call void @safesharp_lock_handle(ptr @safesharp_{{l.Item3}}_lock)
                  ret void
                }
                """),
            new(l.Item2, [l.Item1], $$"""
                define internal void @safesharp_{{l.Item2}}() {
                entry:
                  call void @safesharp_unlock_handle(ptr @safesharp_{{l.Item3}}_lock)
                  ret void
                }
                """),
        }),

        // ADR-0045: .NET runs nothing of the program after this either. Other threads just stop. Not inlined, as fail.
        new(Exit, [CExit], """
            define internal i64 @safesharp_exit(i32 %status) noinline {
            entry:
              br label %exit
            exit:
              call void @_exit(i32 %status)
              br label %exit
            }
            """),

        // Main stores both before the program starts. The first argument is the name of the program.
        new(Arguments, [], """
            @safesharp_arguments_length = internal global i32 0
            @safesharp_arguments = internal global ptr null
            """),
        new(ArgumentCount, [Arguments], """
            define internal i64 @safesharp_argument_count() {
            entry:
              %all = load i32, ptr @safesharp_arguments_length
              %has_any = icmp sgt i32 %all, 1
              %others = sub i32 %all, 1
              %count = select i1 %has_any, i32 %others, i32 0
              %wide = zext i32 %count to i64
              ret i64 %wide
            }
            """),

        // ADR-0037: the network has the high byte of a port first.
        new(SwapPort, [], """
            define internal i16 @safesharp_swap_port(i16 %port) {
            entry:
              %high = lshr i16 %port, 8
              %low = shl i16 %port, 8
              %swapped = or i16 %high, %low
              ret i16 %swapped
            }
            """),
        // ADR-0057: %address already has its first number in the lowest byte, which is the first in memory.
        new(InternetAddress, [SwapPort], $$"""
            define internal void @safesharp_internet_address(ptr %target, i32 %address, i32 %port) {
            entry:
              store {{SocketAddress}} { i16 {{InternetFamily}}, i16 0, i32 0, i64 0 }, ptr %target
              %short = trunc i32 %port to i16
              %swapped = call i16 @safesharp_swap_port(i16 %short)
              %port_address = getelementptr {{SocketAddress}}, ptr %target, i32 0, i32 1
              store i16 %swapped, ptr %port_address
              %number_address = getelementptr {{SocketAddress}}, ptr %target, i32 0, i32 2
              store i32 %address, ptr %number_address
              ret void
            }
            """),

        // ADR-0036: the system reads a path up to its zero, so the library must have put one there. Two bytes, for a character
        // of Windows.
        Message(InvalidPath, "path without an end; this is a bug of SafeSharp"),
        new(CheckPath, [InvalidPath], $$"""
            define internal ptr @safesharp_check_path({{ArrayType}} %path) {
            entry:
              %bytes = extractvalue {{ArrayType}} %path, 0
              %length = extractvalue {{ArrayType}} %path, 1
              %long = icmp sge i32 %length, 2
              br i1 %long, label %check, label %invalid
            check:
              %last_index = sub i32 %length, 1
              %previous_index = sub i32 %length, 2
              %last_address = getelementptr i8, ptr %bytes, i32 %last_index
              %previous_address = getelementptr i8, ptr %bytes, i32 %previous_index
              %last = load i8, ptr %last_address
              %previous = load i8, ptr %previous_address
              %both = or i8 %last, %previous
              %ended = icmp eq i8 %both, 0
              br i1 %ended, label %done, label %invalid
            invalid:
              call void @safesharp_fail_{{InvalidPath}}(ptr null)
              br label %invalid
            done:
              ret ptr %bytes
            }
            """),
        new(Allocate, [CAllocate, "out_of_memory"], $$"""
            define internal ptr @safesharp_allocate(i64 %size) {
            entry:
              %object = call ptr @calloc(i64 1, i64 %size)
              %failed = icmp eq ptr %object, null
              br i1 %failed, label %out_of_memory, label %done
            out_of_memory:
              call void @safesharp_fail_out_of_memory(ptr null)
              br label %out_of_memory
            done:
              ret ptr %object
            }
            """),

        // The size of the largest array of the largest struct fits in an i64.
        new(AllocateArray, [Allocate, "negative_length", "out_of_memory"], $$"""
            define internal {{ArrayType}} @safesharp_allocate_array(i32 %length, i64 %element_size, ptr %at) {
            entry:
              %negative = icmp slt i32 %length, 0
              br i1 %negative, label %invalid, label %check_maximum
            invalid:
              call void @safesharp_fail_negative_length(ptr %at)
              br label %invalid
            check_maximum:
              %excessive = icmp sgt i32 %length, {{MaxArrayLength}}
              br i1 %excessive, label %out_of_memory, label %allocate
            out_of_memory:
              call void @safesharp_fail_out_of_memory(ptr %at)
              br label %out_of_memory
            allocate:
              %count = zext i32 %length to i64
              %bytes = mul i64 %count, %element_size
              %empty = icmp eq i64 %bytes, 0
              %size = select i1 %empty, i64 1, i64 %bytes
              %elements = call ptr @safesharp_allocate(i64 %size)
              %address = insertvalue {{ArrayType}} zeroinitializer, ptr %elements, 0
              %array = insertvalue {{ArrayType}} %address, i32 %length, 1
              ret {{ArrayType}} %array
            }
            """),

        // Every element is the empty string, which is a constant, so nothing counts its owners.
        new(AllocateTexts, [AllocateArray], $$"""
            define internal {{ArrayType}} @safesharp_allocate_texts(i32 %length, i64 %element_size, {{StringType}} %empty, ptr %at) {
            entry:
              %array = call {{ArrayType}} @safesharp_allocate_array(i32 %length, i64 %element_size, ptr %at)
              %elements = extractvalue {{ArrayType}} %array, 0
              %count = zext i32 %length to i64
              br label %check
            check:
              %index = phi i64 [ 0, %entry ], [ %next, %store ]
              %done = icmp eq i64 %index, %count
              br i1 %done, label %finish, label %store
            store:
              %element = getelementptr {{StringType}}, ptr %elements, i64 %index
              store {{StringType}} %empty, ptr %element
              %next = add i64 %index, 1
              br label %check
            finish:
              ret {{ArrayType}} %array
            }
            """),

        // Compared as unsigned, so that a negative index is above every length.
        new(CheckIndex, ["index_out_of_range"], """
            define internal i64 @safesharp_check_index(i32 %length, i32 %index, ptr %at) {
            entry:
              %valid = icmp ult i32 %index, %length
              br i1 %valid, label %done, label %invalid
            invalid:
              call void @safesharp_fail_index_out_of_range(ptr %at)
              br label %invalid
            done:
              %offset = zext i32 %index to i64
              ret i64 %offset
            }
            """),

        // For an owner that the program claims not to be null.
        CheckObject(CheckAsserted, "null_reference"),

        // For one that the compiler has proven not to be null. It checks nevertheless, because a wrong proof must not lead
        // to an access without an object.
        CheckObject(CheckProven, "unexpected_null"),

        // ADR-0051: an object behind an interface starts with the number of its class.
        new(IsClass, [], """
            define internal i1 @safesharp_is_class(ptr %object, i32 %class) {
            entry:
              %missing = icmp eq ptr %object, null
              br i1 %missing, label %done, label %look
            look:
              %number = load i32, ptr %object
              %same = icmp eq i32 %number, %class
              br label %done
            done:
              %result = phi i1 [ false, %entry ], [ %same, %look ]
              ret i1 %result
            }
            """),
        new(CheckClass, [IsClass, UnexpectedClass], """
            define internal void @safesharp_check_class(ptr %object, i32 %class, ptr %at) {
            entry:
              %same = call i1 @safesharp_is_class(ptr %object, i32 %class)
              br i1 %same, label %done, label %invalid
            invalid:
              call void @safesharp_fail_unexpected_class(ptr %at)
              br label %invalid
            done:
              ret void
            }
            """),
        new(CheckDivisor, ["division_by_zero"], """
            define internal void @safesharp_check_divisor(i1 %is_zero, ptr %at) {
            entry:
              br i1 %is_zero, label %invalid, label %done
            invalid:
              call void @safesharp_fail_division_by_zero(ptr %at)
              br label %invalid
            done:
              ret void
            }
            """),
        new(CheckOverflow, ["arithmetic_overflow"], """
            define internal void @safesharp_check_overflow(i1 %overflows, ptr %at) {
            entry:
              br i1 %overflows, label %invalid, label %done
            invalid:
              call void @safesharp_fail_arithmetic_overflow(ptr %at)
              br label %invalid
            done:
              ret void
            }
            """),
        CheckDivision(CheckDivision32, 32, int.MinValue),
        CheckDivision(CheckDivision64, 64, long.MinValue),

        // ADR-0027: the count is zero for a literal, which is constant memory and never freed or written, and otherwise the
        // number of places that have the string. The checked heap can place it at an address that is not a multiple of 8.
        new(ShareText, [], $$"""
            define internal void @safesharp_share_text({{StringType}} %text) {
            entry:
              %characters = extractvalue {{StringType}} %text, 0
              %missing = icmp eq ptr %characters, null
              br i1 %missing, label %done, label %check
            check:
              %address = getelementptr i8, ptr %characters, i64 -8
              %count = load i64, ptr %address, align 2
              %literal = icmp eq i64 %count, 0
              br i1 %literal, label %done, label %add
            add:
              %more = add i64 %count, 1
              store i64 %more, ptr %address, align 2
              br label %done
            done:
              ret void
            }
            """),
        new(ReleaseText, [Free], $$"""
            define internal void @safesharp_release_text({{StringType}} %text) {
            entry:
              %characters = extractvalue {{StringType}} %text, 0
              %missing = icmp eq ptr %characters, null
              br i1 %missing, label %done, label %check
            check:
              %address = getelementptr i8, ptr %characters, i64 -8
              %count = load i64, ptr %address, align 2
              %literal = icmp eq i64 %count, 0
              br i1 %literal, label %done, label %subtract
            subtract:
              %last = icmp eq i64 %count, 1
              br i1 %last, label %free, label %store
            store:
              %less = sub i64 %count, 1
              store i64 %less, ptr %address, align 2
              br label %done
            free:
              call void @free(ptr %address)
              br label %done
            done:
              ret void
            }
            """),

        // ADR-0054: the count is the number of places that have the object. It cannot overflow, because each of them has eight bytes.
        // Null has no count. The last share is given up without changing the count, and its owner then frees the object.
        new(ShareObject, [], """
            define internal void @safesharp_share_object(ptr %object, ptr %address) {
            entry:
              %missing = icmp eq ptr %object, null
              br i1 %missing, label %done, label %add
            add:
              %count = load i64, ptr %address
              %more = add i64 %count, 1
              store i64 %more, ptr %address
              br label %done
            done:
              ret void
            }
            """),
        new(ReleaseObject, [], """
            define internal ptr @safesharp_release_object(ptr %object, ptr %address) {
            entry:
              %missing = icmp eq ptr %object, null
              br i1 %missing, label %kept, label %check
            check:
              %count = load i64, ptr %address
              %last = icmp eq i64 %count, 1
              br i1 %last, label %free, label %store
            store:
              %less = sub i64 %count, 1
              store i64 %less, ptr %address
              br label %kept
            free:
              ret ptr %object
            kept:
              ret ptr null
            }
            """),

        // One share of a new string. Its characters are zero, and the caller stores all of them. The sum of the lengths of all
        // pieces fits in an i64, and so does the size.
        new(CreateText, [Allocate, "out_of_memory"], $$"""
            define internal {{StringType}} @safesharp_create_text(i64 %length) {
            entry:
              %excessive = icmp ugt i64 %length, {{MaxTextLength}}
              br i1 %excessive, label %out_of_memory, label %allocate
            out_of_memory:
              call void @safesharp_fail_out_of_memory(ptr null)
              br label %out_of_memory
            allocate:
              %characters_size = mul i64 %length, 2
              %size = add i64 %characters_size, 8
              %address = call ptr @safesharp_allocate(i64 %size)
              store i64 1, ptr %address, align 2
              %characters = getelementptr i8, ptr %address, i64 8
              %count = trunc i64 %length to i32
              %partial = insertvalue {{StringType}} zeroinitializer, ptr %characters, 0
              %text = insertvalue {{StringType}} %partial, i32 %count, 1
              ret {{StringType}} %text
            }
            """),
        new(CheckSlice, ["argument_out_of_range"], """
            define internal void @safesharp_check_slice(i32 %available, i32 %start, i32 %length, ptr %at) {
            entry:
              %negative_start = icmp slt i32 %start, 0
              %negative_length = icmp slt i32 %length, 0
              %negative = or i1 %negative_start, %negative_length
              %wide_start = zext i32 %start to i64
              %wide_length = zext i32 %length to i64
              %end = add i64 %wide_start, %wide_length
              %limit = zext i32 %available to i64
              %outside = icmp ugt i64 %end, %limit
              %wrong = or i1 %negative, %outside
              br i1 %wrong, label %invalid, label %done
            invalid:
              call void @safesharp_fail_argument_out_of_range(ptr %at)
              br label %invalid
            done:
              ret void
            }
            """),
        new(RepeatCharacter, [CreateText, "argument_out_of_range"], $$"""
            define internal {{StringType}} @safesharp_repeat_character(i16 %character, i32 %count, ptr %at) {
            entry:
              %negative = icmp slt i32 %count, 0
              br i1 %negative, label %invalid, label %create
            invalid:
              call void @safesharp_fail_argument_out_of_range(ptr %at)
              br label %invalid
            create:
              %length = zext i32 %count to i64
              %text = call {{StringType}} @safesharp_create_text(i64 %length)
              %characters = extractvalue {{StringType}} %text, 0
              br label %next
            next:
              %index = phi i64 [ 0, %create ], [ %following, %fill ]
              %done = icmp eq i64 %index, %length
              br i1 %done, label %finish, label %fill
            fill:
              %target = getelementptr i16, ptr %characters, i64 %index
              store i16 %character, ptr %target
              %following = add i64 %index, 1
              br label %next
            finish:
              ret {{StringType}} %text
            }
            """),
        new(AppendCharacters, [], """
            define internal void @safesharp_append_characters(ptr %target, ptr %source, i32 %count) {
            entry:
              %length = zext i32 %count to i64
              br label %next
            next:
              %index = phi i64 [ 0, %entry ], [ %following, %copy ]
              %done = icmp eq i64 %index, %length
              br i1 %done, label %finish, label %copy
            copy:
              %from = getelementptr i16, ptr %source, i64 %index
              %to = getelementptr i16, ptr %target, i64 %index
              %character = load i16, ptr %from
              store i16 %character, ptr %to
              %following = add i64 %index, 1
              br label %next
            finish:
              ret void
            }
            """),
        new(AppendBool, [AppendCharacters], """
            @safesharp_true_text = private constant [4 x i16] [i16 84, i16 114, i16 117, i16 101]
            @safesharp_false_text = private constant [5 x i16] [i16 70, i16 97, i16 108, i16 115, i16 101]

            define internal void @safesharp_append_bool(ptr %target, i1 %value) {
            entry:
              %source = select i1 %value, ptr @safesharp_true_text, ptr @safesharp_false_text
              %length = select i1 %value, i32 4, i32 5
              call void @safesharp_append_characters(ptr %target, ptr %source, i32 %length)
              ret void
            }
            """),

        // The digits of a number without its sign, and the minus sign of a negative one.
        new(MeasureInteger, [], """
            define internal i32 @safesharp_measure_integer(i64 %magnitude, i1 %negative) {
            entry:
              %sign = zext i1 %negative to i32
              br label %next
            next:
              %count = phi i32 [ %sign, %entry ], [ %more, %next ]
              %remaining = phi i64 [ %magnitude, %entry ], [ %quotient, %next ]
              %quotient = udiv i64 %remaining, 10
              %more = add i32 %count, 1
              %done = icmp eq i64 %quotient, 0
              br i1 %done, label %finish, label %next
            finish:
              ret i32 %more
            }
            """),

        // From the last digit to the first. The length is the result of measure_integer for the same number.
        new(AppendInteger, [], """
            define internal void @safesharp_append_integer(ptr %target, i64 %magnitude, i1 %negative, i32 %length) {
            entry:
              br i1 %negative, label %minus, label %next
            minus:
              store i16 45, ptr %target
              br label %next
            next:
              %position = phi i32 [ %length, %entry ], [ %length, %minus ], [ %previous, %next ]
              %remaining = phi i64 [ %magnitude, %entry ], [ %magnitude, %minus ], [ %quotient, %next ]
              %quotient = udiv i64 %remaining, 10
              %digit = urem i64 %remaining, 10
              %narrow = trunc i64 %digit to i16
              %character = add i16 %narrow, 48
              %previous = sub i32 %position, 1
              %place = getelementptr i16, ptr %target, i32 %previous
              store i16 %character, ptr %place
              %done = icmp eq i64 %quotient, 0
              br i1 %done, label %finish, label %next
            finish:
              ret void
            }
            """),
        new(AreEqual, [], $$"""
            define internal i1 @safesharp_are_equal({{StringType}} %left, {{StringType}} %right) {
            entry:
              %left_length = extractvalue {{StringType}} %left, 1
              %right_length = extractvalue {{StringType}} %right, 1
              %same_length = icmp eq i32 %left_length, %right_length
              br i1 %same_length, label %check, label %different
            check:
              %left_characters = extractvalue {{StringType}} %left, 0
              %right_characters = extractvalue {{StringType}} %right, 0
              %left_missing = icmp eq ptr %left_characters, null
              %right_missing = icmp eq ptr %right_characters, null
              %same_missing = icmp eq i1 %left_missing, %right_missing
              br i1 %same_missing, label %start, label %different
            start:
              %length = zext i32 %left_length to i64
              br label %next
            next:
              %index = phi i64 [ 0, %start ], [ %following, %compare ]
              %done = icmp eq i64 %index, %length
              br i1 %done, label %equal, label %compare
            compare:
              %left_address = getelementptr i16, ptr %left_characters, i64 %index
              %right_address = getelementptr i16, ptr %right_characters, i64 %index
              %left_character = load i16, ptr %left_address
              %right_character = load i16, ptr %right_address
              %following = add i64 %index, 1
              %same = icmp eq i16 %left_character, %right_character
              br i1 %same, label %next, label %different
            equal:
              ret i1 true
            different:
              ret i1 false
            }
            """),
        // ADR-0019: nothing if the output is dropped (LlvmRuntime.Windows.cs) and after a closed pipe, as on .NET. Every
        // other error fails, and so does a write of fewer bytes than asked: .NET ignores the count, but it writes other
        // pieces than this program, so after it the same bytes cannot follow. A larger count is accepted, as on .NET.
        new(WriteBytes, [CWrite, SetBinaryMode, OutputUsable, SystemError, CannotWrite], $$"""
            @safesharp_descriptor = internal global i32 1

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
              %broken = icmp eq i32 %code, {{BrokenPipeError}}
              %closing = icmp eq i32 %code, {{NoDataError}}
              %disconnected = icmp eq i32 %code, {{PipeNotConnectedError}}
              %either = or i1 %broken, %closing
              %closed = or i1 %either, %disconnected
              br i1 %closed, label %done, label %refused
            refused:
              call void @safesharp_fail_{{CannotWrite}}(ptr null)
              br label %refused
            done:
              ret void
            }
            """),

        // ADR-0031: the UTF-8 bytes of one UTF-16 unit, at most 6, and their number. .NET remembers a high surrogate until it knows
        // the next unit, also in the next call. Without a low one it becomes U+FFFD, and at the end of the program nothing.
        new(EncodeCharacter, [], """
            @safesharp_high_surrogate = internal global i16 0

            define internal i32 @safesharp_encode_character(ptr %target, i16 %character) {
            entry:
              %code = zext i16 %character to i32
              %kind = and i32 %code, 64512
              %is_low = icmp eq i32 %kind, 56320
              %high = load i16, ptr @safesharp_high_surrogate
              %none = icmp eq i16 %high, 0
              br i1 %none, label %single, label %after_high
            after_high:
              store i16 0, ptr @safesharp_high_surrogate
              br i1 %is_low, label %pair, label %alone
            pair:
              %wide_high = zext i16 %high to i32
              %upper = mul i32 %wide_high, 1024
              %sum = add i32 %upper, %code
              %point = sub i32 %sum, 56613888
              %pair_first = lshr i32 %point, 18
              %pair_lead = or i32 %pair_first, 240
              %pair_second_bits = lshr i32 %point, 12
              %pair_second = and i32 %pair_second_bits, 63
              %pair_second_byte = or i32 %pair_second, 128
              %pair_third_bits = lshr i32 %point, 6
              %pair_third = and i32 %pair_third_bits, 63
              %pair_third_byte = or i32 %pair_third, 128
              %pair_fourth = and i32 %point, 63
              %pair_fourth_byte = or i32 %pair_fourth, 128
              call void @safesharp_store_byte(ptr %target, i32 0, i32 %pair_lead)
              call void @safesharp_store_byte(ptr %target, i32 1, i32 %pair_second_byte)
              call void @safesharp_store_byte(ptr %target, i32 2, i32 %pair_third_byte)
              call void @safesharp_store_byte(ptr %target, i32 3, i32 %pair_fourth_byte)
              ret i32 4
            alone:
              call void @safesharp_store_byte(ptr %target, i32 0, i32 239)
              call void @safesharp_store_byte(ptr %target, i32 1, i32 191)
              call void @safesharp_store_byte(ptr %target, i32 2, i32 189)
              br label %single
            single:
              %start = phi i32 [ 0, %entry ], [ 3, %alone ]
              %ascii = icmp ult i32 %code, 128
              br i1 %ascii, label %one, label %longer
            one:
              call void @safesharp_store_byte(ptr %target, i32 %start, i32 %code)
              %after_one = add i32 %start, 1
              ret i32 %after_one
            longer:
              %short = icmp ult i32 %code, 2048
              br i1 %short, label %two, label %surrogate
            two:
              %two_lead_bits = lshr i32 %code, 6
              %two_lead = or i32 %two_lead_bits, 192
              %two_rest = and i32 %code, 63
              %two_byte = or i32 %two_rest, 128
              %two_position = add i32 %start, 1
              call void @safesharp_store_byte(ptr %target, i32 %start, i32 %two_lead)
              call void @safesharp_store_byte(ptr %target, i32 %two_position, i32 %two_byte)
              %after_two = add i32 %start, 2
              ret i32 %after_two
            surrogate:
              %is_high = icmp eq i32 %kind, 55296
              br i1 %is_high, label %remember, label %three
            remember:
              store i16 %character, ptr @safesharp_high_surrogate
              ret i32 %start
            three:
              %written = select i1 %is_low, i32 65533, i32 %code
              %three_lead_bits = lshr i32 %written, 12
              %three_lead = or i32 %three_lead_bits, 224
              %three_second_bits = lshr i32 %written, 6
              %three_second = and i32 %three_second_bits, 63
              %three_second_byte = or i32 %three_second, 128
              %three_third = and i32 %written, 63
              %three_third_byte = or i32 %three_third, 128
              %three_second_position = add i32 %start, 1
              %three_third_position = add i32 %start, 2
              call void @safesharp_store_byte(ptr %target, i32 %start, i32 %three_lead)
              call void @safesharp_store_byte(ptr %target, i32 %three_second_position, i32 %three_second_byte)
              call void @safesharp_store_byte(ptr %target, i32 %three_third_position, i32 %three_third_byte)
              %after_three = add i32 %start, 3
              ret i32 %after_three
            }

            define internal void @safesharp_store_byte(ptr %target, i32 %position, i32 %value) {
            entry:
              %offset = zext i32 %position to i64
              %address = getelementptr i8, ptr %target, i64 %offset
              %byte = trunc i32 %value to i8
              store i8 %byte, ptr %address
              ret void
            }
            """),

        // ADR-0040: what consecutive writes have in common is one system call. The emitter calls this before it does anything else, so
        // the buffer is empty whenever a program can fail, read or end.
        new(FlushOutput, [WriteBytes], $$"""
            @safesharp_output = internal global [{{OutputSize}} x i8] zeroinitializer
            @safesharp_output_length = internal global i32 0

            define internal void @safesharp_flush_output() {
            entry:
              %length = load i32, ptr @safesharp_output_length
              store i32 0, ptr @safesharp_output_length
              call void @safesharp_write_bytes(ptr @safesharp_output, i32 %length)
              ret void
            }
            """),

        // ADR-0045: from now on, the program writes to this descriptor, 1 or 2. Only between two statements, when the buffer is empty.
        // Each has its own half of a surrogate pair.
        new(SwitchOutput, [WriteBytes, EncodeCharacter, SwitchMode], """
            @safesharp_other_surrogate = internal global i16 0

            define internal void @safesharp_switch_output(i32 %descriptor) {
            entry:
              store i32 %descriptor, ptr @safesharp_descriptor
              %other = load i16, ptr @safesharp_other_surrogate
              %current = load i16, ptr @safesharp_high_surrogate
              store i16 %other, ptr @safesharp_high_surrogate
              store i16 %current, ptr @safesharp_other_surrogate
              call void @safesharp_switch_mode(i32 %descriptor)
              ret void
            }
            """),

        // The address of a number of free bytes at the end of the buffer, which must be far smaller than the buffer.
        new(ReserveOutput, [FlushOutput], $$"""
            define internal ptr @safesharp_reserve_output(i32 %needed) {
            entry:
              %length = load i32, ptr @safesharp_output_length
              %end = add i32 %length, %needed
              %fits = icmp ule i32 %end, {{OutputSize}}
              br i1 %fits, label %done, label %flush
            flush:
              call void @safesharp_flush_output()
              br label %done
            done:
              %start = phi i32 [ %length, %entry ], [ 0, %flush ]
              %offset = zext i32 %start to i64
              %address = getelementptr i8, ptr @safesharp_output, i64 %offset
              ret ptr %address
            }
            """),
        new(WriteCharacter, [ReserveOutput, EncodeCharacter], """
            define internal void @safesharp_write_character(i16 %character) {
            entry:
              %target = call ptr @safesharp_reserve_output(i32 6)
              %size = call i32 @safesharp_encode_character(ptr %target, i16 %character)
              %length = load i32, ptr @safesharp_output_length
              %more = add i32 %length, %size
              store i32 %more, ptr @safesharp_output_length
              ret void
            }
            """),
        new(WriteText, [WriteCharacter], $$"""
            define internal void @safesharp_write_text({{StringType}} %text) {
            entry:
              %characters = extractvalue {{StringType}} %text, 0
              %text_length = extractvalue {{StringType}} %text, 1
              %length = zext i32 %text_length to i64
              br label %next
            next:
              %index = phi i64 [ 0, %entry ], [ %following, %convert ]
              %done = icmp eq i64 %index, %length
              br i1 %done, label %finish, label %convert
            convert:
              %source = getelementptr i16, ptr %characters, i64 %index
              %character = load i16, ptr %source
              call void @safesharp_write_character(i16 %character)
              %following = add i64 %index, 1
              br label %next
            finish:
              ret void
            }
            """),

        // Bytes of ASCII, which are no surrogate, so a remembered one stays alone.
        new(WriteAscii, [WriteCharacter], """
            define internal void @safesharp_write_ascii(ptr %bytes, i32 %length) {
            entry:
              br label %next
            next:
              %index = phi i32 [ 0, %entry ], [ %following, %copy ]
              %done = icmp eq i32 %index, %length
              br i1 %done, label %finish, label %copy
            copy:
              %offset = zext i32 %index to i64
              %source = getelementptr i8, ptr %bytes, i64 %offset
              %byte = load i8, ptr %source
              %character = zext i8 %byte to i16
              call void @safesharp_write_character(i16 %character)
              %following = add i32 %index, 1
              br label %next
            finish:
              ret void
            }
            """),
        new(WriteBool, [WriteAscii], """
            @safesharp_true = private constant [4 x i8] c"True"
            @safesharp_false = private constant [5 x i8] c"False"

            define internal void @safesharp_write_bool(i1 %value) {
            entry:
              %bytes = select i1 %value, ptr @safesharp_true, ptr @safesharp_false
              %length = select i1 %value, i32 4, i32 5
              call void @safesharp_write_ascii(ptr %bytes, i32 %length)
              ret void
            }
            """),

        // From the last digit to the first. The largest number has 20 digits.
        new(WriteUnsigned, [WriteAscii], """
            define internal void @safesharp_write_unsigned(i64 %value) {
            entry:
              %buffer = alloca [20 x i8]
              br label %next
            next:
              %position = phi i64 [ 20, %entry ], [ %previous, %next ]
              %remaining = phi i64 [ %value, %entry ], [ %quotient, %next ]
              %quotient = udiv i64 %remaining, 10
              %digit = urem i64 %remaining, 10
              %digit_byte = trunc i64 %digit to i8
              %byte = add i8 %digit_byte, 48
              %previous = sub i64 %position, 1
              %target = getelementptr i8, ptr %buffer, i64 %previous
              store i8 %byte, ptr %target
              %more = icmp ne i64 %quotient, 0
              br i1 %more, label %next, label %done
            done:
              %count = sub i64 20, %previous
              %length = trunc i64 %count to i32
              call void @safesharp_write_ascii(ptr %target, i32 %length)
              ret void
            }
            """),
        new(WriteSigned, [WriteUnsigned, WriteCharacter], """
            define internal void @safesharp_write_signed(i64 %value) {
            entry:
              %negative = icmp slt i64 %value, 0
              br i1 %negative, label %minus, label %positive
            minus:
              call void @safesharp_write_character(i16 45)
              %magnitude = sub i64 0, %value
              call void @safesharp_write_unsigned(i64 %magnitude)
              ret void
            positive:
              call void @safesharp_write_unsigned(i64 %value)
              ret void
            }
            """),

        // Returns false at the end of the input, which a missing handle (LlvmRuntime.Windows.cs) and a closed pipe also are,
        // as on .NET (ADR-0019). _read already returns 0 when the writer of a pipe is gone. Every other error fails.
        new(FillInput, [CRead, SetBinaryMode, InputUsable, SystemError, CannotRead], $$"""
            @safesharp_input = internal global [4096 x i8] zeroinitializer
            @safesharp_input_position = internal global i32 0
            @safesharp_input_length = internal global i32 0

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
              %broken = icmp eq i32 %code, {{BrokenPipeError}}
              %closing = icmp eq i32 %code, {{NoDataError}}
              %ended = or i1 %broken, %closing
              br i1 %ended, label %end, label %unreadable
            unreadable:
              call void @safesharp_fail_{{CannotRead}}(ptr null)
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
            """),

        // The next UTF-16 unit of the input, which is UTF-8, or -1 at its end. ADR-0031: like .NET, one U+FFFD for each longest start
        // of a valid sequence that does not go on. The byte after it is only looked at, so it is read again.
        new(ReadInput, [PeekInput], """
            @safesharp_low_surrogate = internal global i32 0

            define internal i32 @safesharp_read_input() {
            entry:
              %low = load i32, ptr @safesharp_low_surrogate
              %none = icmp eq i32 %low, 0
              br i1 %none, label %start, label %second_half
            second_half:
              store i32 0, ptr @safesharp_low_surrogate
              ret i32 %low
            start:
              %first = call i32 @safesharp_peek_input()
              %ended = icmp slt i32 %first, 0
              br i1 %ended, label %end, label %take
            end:
              ret i32 -1
            take:
              call void @safesharp_skip_input()
              %ascii = icmp ult i32 %first, 128
              br i1 %ascii, label %single, label %lead
            single:
              ret i32 %first
            lead:
              switch i32 %first, label %by_range [
                i32 224, label %three_from_a0
                i32 237, label %three_to_9f
                i32 240, label %four_from_90
                i32 244, label %four_to_8f
              ]
            by_range:
              %from_c2 = icmp uge i32 %first, 194
              %below_e0 = icmp ult i32 %first, 224
              %two = and i1 %from_c2, %below_e0
              br i1 %two, label %two_bytes, label %not_two
            not_two:
              %from_e0 = icmp uge i32 %first, 224
              %below_f0 = icmp ult i32 %first, 240
              %three = and i1 %from_e0, %below_f0
              br i1 %three, label %three_bytes, label %not_three
            not_three:
              %from_f0 = icmp uge i32 %first, 240
              %below_f4 = icmp ult i32 %first, 244
              %four = and i1 %from_f0, %below_f4
              br i1 %four, label %four_bytes, label %invalid
            two_bytes:
              %two_bits = and i32 %first, 31
              br label %next
            three_from_a0:
              br label %next
            three_to_9f:
              br label %next
            three_bytes:
              %three_bits = and i32 %first, 15
              br label %next
            four_from_90:
              br label %next
            four_to_8f:
              br label %next
            four_bytes:
              %four_bits = and i32 %first, 7
              br label %next
            next:
              %needed = phi i32 [ 1, %two_bytes ], [ 2, %three_from_a0 ], [ 2, %three_to_9f ], [ 2, %three_bytes ], [ 3, %four_from_90 ], [ 3, %four_to_8f ], [ 3, %four_bytes ], [ %fewer, %append ]
              %bits = phi i32 [ %two_bits, %two_bytes ], [ 0, %three_from_a0 ], [ 13, %three_to_9f ], [ %three_bits, %three_bytes ], [ 0, %four_from_90 ], [ 4, %four_to_8f ], [ %four_bits, %four_bytes ], [ %more_bits, %append ]
              %least = phi i32 [ 128, %two_bytes ], [ 160, %three_from_a0 ], [ 128, %three_to_9f ], [ 128, %three_bytes ], [ 144, %four_from_90 ], [ 128, %four_to_8f ], [ 128, %four_bytes ], [ 128, %append ]
              %most = phi i32 [ 191, %two_bytes ], [ 191, %three_from_a0 ], [ 159, %three_to_9f ], [ 191, %three_bytes ], [ 191, %four_from_90 ], [ 143, %four_to_8f ], [ 191, %four_bytes ], [ 191, %append ]
              %following = call i32 @safesharp_peek_input()
              %is_above = icmp sge i32 %following, %least
              %is_below = icmp sle i32 %following, %most
              %belongs = and i1 %is_above, %is_below
              br i1 %belongs, label %append, label %invalid
            append:
              call void @safesharp_skip_input()
              %shifted = mul i32 %bits, 64
              %six = and i32 %following, 63
              %more_bits = or i32 %shifted, %six
              %fewer = sub i32 %needed, 1
              %complete = icmp eq i32 %fewer, 0
              br i1 %complete, label %whole, label %next
            whole:
              %is_one_unit = icmp ult i32 %more_bits, 65536
              br i1 %is_one_unit, label %unit, label %halves
            unit:
              ret i32 %more_bits
            halves:
              %low_bits = and i32 %more_bits, 1023
              %low_unit = or i32 %low_bits, 56320
              store i32 %low_unit, ptr @safesharp_low_surrogate
              %rest = sub i32 %more_bits, 65536
              %high_bits = lshr i32 %rest, 10
              %high_unit = or i32 %high_bits, 55296
              ret i32 %high_unit
            invalid:
              ret i32 65533
            }

            ; Only after a byte that peek_input gave.
            define internal void @safesharp_skip_input() {
            entry:
              %position = load i32, ptr @safesharp_input_position
              %following = add i32 %position, 1
              store i32 %following, ptr @safesharp_input_position
              ret void
            }
            """),

        // The next byte of the input, which stays there, or -1 at its end.
        new(PeekInput, [FillInput], """
            define internal i32 @safesharp_peek_input() {
            entry:
              %available = call i1 @safesharp_fill_input()
              br i1 %available, label %look, label %end
            end:
              ret i32 -1
            look:
              %position = load i32, ptr @safesharp_input_position
              %offset = zext i32 %position to i64
              %source = getelementptr i8, ptr @safesharp_input, i64 %offset
              %byte = load i8, ptr %source
              %character = zext i8 %byte to i32
              ret i32 %character
            }
            """),
    ];

    /// <summary>
    /// What is different in a program with threads, see ADR-0038. The count of a string or shared object is atomic. Whoever frees one sees all
    /// that the others did before they gave up their shares.
    /// </summary>
    private static readonly Function[] ThreadedFunctions =
    [
        new(ShareText, [], $$"""
            define internal void @safesharp_share_text({{StringType}} %text) {
            entry:
              %characters = extractvalue {{StringType}} %text, 0
              %missing = icmp eq ptr %characters, null
              br i1 %missing, label %done, label %check
            check:
              %address = getelementptr i8, ptr %characters, i64 -8
              %count = load atomic i64, ptr %address monotonic, align 8
              %literal = icmp eq i64 %count, 0
              br i1 %literal, label %done, label %add
            add:
              %before = atomicrmw add ptr %address, i64 1 monotonic, align 8
              br label %done
            done:
              ret void
            }
            """),
        new(ReleaseText, [Free], $$"""
            define internal void @safesharp_release_text({{StringType}} %text) {
            entry:
              %characters = extractvalue {{StringType}} %text, 0
              %missing = icmp eq ptr %characters, null
              br i1 %missing, label %done, label %check
            check:
              %address = getelementptr i8, ptr %characters, i64 -8
              %count = load atomic i64, ptr %address monotonic, align 8
              %literal = icmp eq i64 %count, 0
              br i1 %literal, label %done, label %subtract
            subtract:
              %before = atomicrmw sub ptr %address, i64 1 release, align 8
              %last = icmp eq i64 %before, 1
              br i1 %last, label %free, label %done
            free:
              fence acquire
              call void @free(ptr %address)
              br label %done
            done:
              ret void
            }
            """),
        new(ShareObject, [], """
            define internal void @safesharp_share_object(ptr %object, ptr %address) {
            entry:
              %missing = icmp eq ptr %object, null
              br i1 %missing, label %done, label %add
            add:
              %before = atomicrmw add ptr %address, i64 1 monotonic, align 8
              br label %done
            done:
              ret void
            }
            """),
        new(ReleaseObject, [], """
            define internal ptr @safesharp_release_object(ptr %object, ptr %address) {
            entry:
              %missing = icmp eq ptr %object, null
              br i1 %missing, label %kept, label %subtract
            subtract:
              %before = atomicrmw sub ptr %address, i64 1 release, align 8
              %last = icmp eq i64 %before, 1
              br i1 %last, label %free, label %kept
            free:
              fence acquire
              ret ptr %object
            kept:
              ret ptr null
            }
            """),
    ];

    private readonly HashSet<string> _used = [];

    /// <inheritdoc cref="LlvmRuntime(NativeTarget, bool)"/>
    public bool HasThreads => hasThreads;

    /// <summary>Adds a function and everything that it needs, and returns its symbol.</summary>
    public string Use(string name)
    {
        var function = FunctionOf(name);
        if (_used.Add(name))
        {
            foreach (string needed in function.Needs)
            {
                Use(needed);
            }
        }

        return name == Free ? "@free" : $"@safesharp_{name}";
    }

    /// <summary>Adds the function that ends the program for this reason, and returns its symbol.</summary>
    public string UseFailure(MirFailure reason)
    {
        string name = reason switch
        {
            MirFailure.ArgumentOutOfRange => "argument_out_of_range",
            MirFailure.InvalidArgument => "invalid_argument",
            MirFailure.EmptyCollection => "empty_collection",
            MirFailure.KeyNotFound => "key_not_found",
            MirFailure.ArithmeticOverflow => "arithmetic_overflow",
            MirFailure.NotANumber => "not_a_number",
            MirFailure.NoResultValue => "no_result_value",
            MirFailure.NoResultError => "no_result_error",
            MirFailure.NoOptionValue => "no_option_value",
            MirFailure.UnmatchedValue => "unmatched_value",
            MirFailure.InvalidFormat => "invalid_format",
            MirFailure.Thrown => "thrown",
            _ => throw new InvalidOperationException($"Unknown failure {reason}."),
        };
        Use(name);
        return $"@safesharp_fail_{name}";
    }

    public bool IsUsed(string name) => _used.Contains(name);

    public void Emit(StringBuilder text)
    {
        foreach (var function in FunctionsOf(target, hasThreads).Where(f => _used.Contains(f.Name)))
        {
            text.Append('\n').Append(function.Text.ReplaceLineEndings("\n")).Append('\n');
        }
    }

    /// <summary>
    /// A function that ends the program with a message. Its argument is the place that the message names, a <see cref="PlaceBlock"/>,
    /// or null.
    /// </summary>
    private static Function Message(string name, string message)
    {
        string line = $"{MessageStart}{message}\\0A";
        int length = line.Length - 2; // The escape sequence is one byte.
        return new Function(name, [Fail], $$"""
            @safesharp_message_{{name}} = private constant [{{length}} x i8] c"{{line}}"

            define internal void @safesharp_fail_{{name}}(ptr %at) {
            entry:
              call void @safesharp_fail(ptr @safesharp_message_{{name}}, i32 {{length}}, ptr %at)
              ret void
            }
            """);
    }

    private static Function CheckObject(string name, string failure) => new(name, [failure], $$"""
        define internal void @safesharp_{{name}}(ptr %object, ptr %at) {
        entry:
          %missing = icmp eq ptr %object, null
          br i1 %missing, label %invalid, label %done
        invalid:
          call void @safesharp_fail_{{failure}}(ptr %at)
          br label %invalid
        done:
          ret void
        }
        """);

    /// <summary>LLVM leaves a signed division undefined if the divisor is zero or if the result does not fit.</summary>
    private static Function CheckDivision(string name, int bits, long minimum) => new(name, [CheckDivisor, "arithmetic_overflow"], $$"""
        define internal void @safesharp_{{name}}(i{{bits}} %dividend, i{{bits}} %divisor, ptr %at) {
        entry:
          %is_zero = icmp eq i{{bits}} %divisor, 0
          call void @safesharp_check_divisor(i1 %is_zero, ptr %at)
          %is_minimum = icmp eq i{{bits}} %dividend, {{minimum}}
          %is_minus_one = icmp eq i{{bits}} %divisor, -1
          %overflows = and i1 %is_minimum, %is_minus_one
          br i1 %overflows, label %invalid, label %done
        invalid:
          call void @safesharp_fail_arithmetic_overflow(ptr %at)
          br label %invalid
        done:
          ret void
        }
        """);

    private sealed record Function(string Name, string[] Needs, string Text);
}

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
internal sealed partial class LlvmRuntime(NativeTarget target)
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
    public const string Free = "free";
    public const string CheckIndex = "check_index";
    public const string CheckAsserted = "check_asserted";
    public const string CheckProven = "check_proven";
    public const string CheckDivisor = "check_divisor";
    public const string CheckDivision32 = "check_division_32";
    public const string CheckDivision64 = "check_division_64";
    public const string ShareText = "share_text";
    public const string ReleaseText = "release_text";
    public const string CreateText = "create_text";
    public const string CheckSlice = "check_slice";
    public const string RepeatCharacter = "repeat_character";
    public const string AppendCharacters = "append_characters";
    public const string AppendBool = "append_bool";
    public const string MeasureInteger = "measure_integer";
    public const string AppendInteger = "append_integer";
    public const string CheckText = "check_text";
    public const string CheckCharacter = "check_character";
    public const string AreEqual = "are_equal";
    public const string WriteText = "write_text";
    public const string WriteCharacter = "write_character";
    public const string WriteBool = "write_bool";
    public const string WriteSigned = "write_signed";
    public const string WriteUnsigned = "write_unsigned";
    public const string ReadInput = "read_input";
    public const string PeekInput = "peek_input";
    public const string SetBinaryMode = "set_binary_mode";

    private const string CAllocate = "c_allocate";
    private const string CWrite = "c_write";
    private const string CRead = "c_read";
    private const string CExit = "c_exit";
    private const string Fail = "fail";
    private const string WriteBytes = "write_bytes";
    private const string ToAscii = "to_ascii";
    private const string FillInput = "fill_input";

    /// <summary>The largest length that .NET supports for an array.</summary>
    private const int MaxArrayLength = 0x7FFF_FFC7;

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

        // The loop keeps the block terminated without assuming that _exit does not return. The same holds for the
        // callers of this function. Not inlined for the reason given for Linux.
        new(Fail, [CWrite, CExit], $$"""
            define internal void @safesharp_fail(ptr %message, i32 %length) noinline {
            entry:
              %written = call i32 @_write(i32 2, ptr %message, i32 %length)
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
        Message("division_by_zero", "division by zero"),
        Message("arithmetic_overflow", "arithmetic overflow"),
        Message("unsupported_character", "character outside of ASCII"),
        Message("argument_out_of_range", "argument out of range"),
        Message("invalid_argument", "invalid argument"),
        Message("empty_collection", "empty collection"),
        Message("key_not_found", "key not found"),
        Message("not_a_number", "not a number"),
        Message("no_result_value", "result has no value"),
        Message("no_result_error", "result has no error"),
        Message("no_option_value", "option has no value"),
        Message("unmatched_value", "unmatched value"),
        new(Allocate, [CAllocate, "out_of_memory"], $$"""
            define internal ptr @safesharp_allocate(i64 %size) {
            entry:
              %object = call ptr @calloc(i64 1, i64 %size)
              %failed = icmp eq ptr %object, null
              br i1 %failed, label %out_of_memory, label %done
            out_of_memory:
              call void @safesharp_fail_out_of_memory()
              br label %out_of_memory
            done:
              ret ptr %object
            }
            """),

        // The size of the largest array of the largest struct fits in an i64.
        new(AllocateArray, [Allocate, "negative_length", "out_of_memory"], $$"""
            define internal {{ArrayType}} @safesharp_allocate_array(i32 %length, i64 %element_size) {
            entry:
              %negative = icmp slt i32 %length, 0
              br i1 %negative, label %invalid, label %check_maximum
            invalid:
              call void @safesharp_fail_negative_length()
              br label %invalid
            check_maximum:
              %excessive = icmp sgt i32 %length, {{MaxArrayLength}}
              br i1 %excessive, label %out_of_memory, label %allocate
            out_of_memory:
              call void @safesharp_fail_out_of_memory()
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

        // Compared as unsigned, so that a negative index is above every length.
        new(CheckIndex, ["index_out_of_range"], """
            define internal i64 @safesharp_check_index(i32 %length, i32 %index) {
            entry:
              %valid = icmp ult i32 %index, %length
              br i1 %valid, label %done, label %invalid
            invalid:
              call void @safesharp_fail_index_out_of_range()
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
        new(CheckDivisor, ["division_by_zero"], """
            define internal void @safesharp_check_divisor(i1 %is_zero) {
            entry:
              br i1 %is_zero, label %invalid, label %done
            invalid:
              call void @safesharp_fail_division_by_zero()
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
        // One share of a new string. Its characters are zero, and the caller stores all of them. The sum of the lengths of all
        // pieces fits in an i64, and so does the size.
        new(CreateText, [Allocate, "out_of_memory"], $$"""
            define internal {{StringType}} @safesharp_create_text(i64 %length) {
            entry:
              %excessive = icmp ugt i64 %length, {{MaxTextLength}}
              br i1 %excessive, label %out_of_memory, label %allocate
            out_of_memory:
              call void @safesharp_fail_out_of_memory()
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
            define internal void @safesharp_check_slice(i32 %available, i32 %start, i32 %length) {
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
              call void @safesharp_fail_argument_out_of_range()
              br label %invalid
            done:
              ret void
            }
            """),
        new(RepeatCharacter, [CreateText, "argument_out_of_range"], $$"""
            define internal {{StringType}} @safesharp_repeat_character(i16 %character, i32 %count) {
            entry:
              %negative = icmp slt i32 %count, 0
              br i1 %negative, label %invalid, label %create
            invalid:
              call void @safesharp_fail_argument_out_of_range()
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
            define internal void @safesharp_write_bytes(ptr %bytes, i32 %length) {
            entry:
              %usable = call i1 @safesharp_output_usable()
              br i1 %usable, label %check, label %done
            check:
              %empty = icmp eq i32 %length, 0
              br i1 %empty, label %done, label %write
            write:
              %written = call i32 @_write(i32 1, ptr %bytes, i32 %length)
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
              call void @safesharp_fail_{{CannotWrite}}()
              br label %refused
            done:
              ret void
            }
            """),

        // .NET converts all other characters in a way that depends on the console. See ADR-0011.
        new(ToAscii, ["unsupported_character"], """
            define internal i8 @safesharp_to_ascii(i16 %character) {
            entry:
              %ascii = icmp ult i16 %character, 128
              br i1 %ascii, label %done, label %unsupported
            unsupported:
              call void @safesharp_fail_unsupported_character()
              br label %unsupported
            done:
              %byte = trunc i16 %character to i8
              ret i8 %byte
            }
            """),
        new(CheckCharacter, [ToAscii], """
            define internal void @safesharp_check_character(i16 %character) {
            entry:
              %byte = call i8 @safesharp_to_ascii(i16 %character)
              ret void
            }
            """),

        // Before any of a text is written, so that the output does not depend on the size of a buffer.
        new(CheckText, [CheckCharacter], $$"""
            define internal void @safesharp_check_text({{StringType}} %text) {
            entry:
              %characters = extractvalue {{StringType}} %text, 0
              %text_length = extractvalue {{StringType}} %text, 1
              %length = zext i32 %text_length to i64
              br label %next
            next:
              %index = phi i64 [ 0, %entry ], [ %following, %check ]
              %done = icmp eq i64 %index, %length
              br i1 %done, label %finish, label %check
            check:
              %source = getelementptr i16, ptr %characters, i64 %index
              %character = load i16, ptr %source
              call void @safesharp_check_character(i16 %character)
              %following = add i64 %index, 1
              br label %next
            finish:
              ret void
            }
            """),
        new(WriteText, [WriteBytes, ToAscii], $$"""
            define internal void @safesharp_write_text({{StringType}} %text) {
            entry:
              %buffer = alloca [256 x i8]
              %characters = extractvalue {{StringType}} %text, 0
              %text_length = extractvalue {{StringType}} %text, 1
              %length = zext i32 %text_length to i64
              br label %next
            next:
              %index = phi i64 [ 0, %entry ], [ %following, %convert ], [ %following, %flush ]
              %count = phi i32 [ 0, %entry ], [ %more, %convert ], [ 0, %flush ]
              %done = icmp eq i64 %index, %length
              br i1 %done, label %finish, label %convert
            convert:
              %source = getelementptr i16, ptr %characters, i64 %index
              %character = load i16, ptr %source
              %byte = call i8 @safesharp_to_ascii(i16 %character)
              %offset = zext i32 %count to i64
              %target = getelementptr i8, ptr %buffer, i64 %offset
              store i8 %byte, ptr %target
              %following = add i64 %index, 1
              %more = add i32 %count, 1
              %full = icmp eq i32 %more, 256
              br i1 %full, label %flush, label %next
            flush:
              call void @safesharp_write_bytes(ptr %buffer, i32 256)
              br label %next
            finish:
              call void @safesharp_write_bytes(ptr %buffer, i32 %count)
              ret void
            }
            """),
        new(WriteCharacter, [WriteBytes, ToAscii], """
            define internal void @safesharp_write_character(i16 %character) {
            entry:
              %buffer = alloca i8
              %byte = call i8 @safesharp_to_ascii(i16 %character)
              store i8 %byte, ptr %buffer
              call void @safesharp_write_bytes(ptr %buffer, i32 1)
              ret void
            }
            """),
        new(WriteBool, [WriteBytes], """
            @safesharp_true = private constant [4 x i8] c"True"
            @safesharp_false = private constant [5 x i8] c"False"

            define internal void @safesharp_write_bool(i1 %value) {
            entry:
              %bytes = select i1 %value, ptr @safesharp_true, ptr @safesharp_false
              %length = select i1 %value, i32 4, i32 5
              call void @safesharp_write_bytes(ptr %bytes, i32 %length)
              ret void
            }
            """),

        // From the last digit to the first. The largest number has 20 digits.
        new(WriteUnsigned, [WriteBytes], """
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
              call void @safesharp_write_bytes(ptr %target, i32 %length)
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
              call void @safesharp_fail_{{CannotRead}}()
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

        // The next character of the input, or -1 at its end.
        new(ReadInput, [FillInput, ToAscii], """
            define internal i32 @safesharp_read_input() {
            entry:
              %available = call i1 @safesharp_fill_input()
              br i1 %available, label %take, label %end
            end:
              ret i32 -1
            take:
              %position = load i32, ptr @safesharp_input_position
              %next = add i32 %position, 1
              store i32 %next, ptr @safesharp_input_position
              %offset = zext i32 %position to i64
              %source = getelementptr i8, ptr @safesharp_input, i64 %offset
              %byte = load i8, ptr %source
              %wide = zext i8 %byte to i16
              %ascii = call i8 @safesharp_to_ascii(i16 %wide)
              %character = zext i8 %ascii to i32
              ret i32 %character
            }
            """),

        // The next byte of the input, which stays there, or -1 at its end. The program may never read the byte, so one
        // outside of ASCII is no error here.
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

    private readonly HashSet<string> _used = [];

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
            _ => throw new InvalidOperationException($"Unknown failure {reason}."),
        };
        Use(name);
        return $"@safesharp_fail_{name}";
    }

    public bool IsUsed(string name) => _used.Contains(name);

    public void Emit(StringBuilder text)
    {
        foreach (var function in FunctionsOf(target).Where(f => _used.Contains(f.Name)))
        {
            text.Append('\n').Append(function.Text.ReplaceLineEndings("\n")).Append('\n');
        }
    }

    /// <summary>A function that ends the program with a message.</summary>
    private static Function Message(string name, string message)
    {
        string line = $"safesharp: {message}\\0A";
        int length = line.Length - 2; // The escape sequence is one byte.
        return new Function(name, [Fail], $$"""
            @safesharp_message_{{name}} = private constant [{{length}} x i8] c"{{line}}"

            define internal void @safesharp_fail_{{name}}() {
            entry:
              call void @safesharp_fail(ptr @safesharp_message_{{name}}, i32 {{length}})
              ret void
            }
            """);
    }

    private static Function CheckObject(string name, string failure) => new(name, [failure], $$"""
        define internal void @safesharp_{{name}}(ptr %object) {
        entry:
          %missing = icmp eq ptr %object, null
          br i1 %missing, label %invalid, label %done
        invalid:
          call void @safesharp_fail_{{failure}}()
          br label %invalid
        done:
          ret void
        }
        """);

    /// <summary>LLVM leaves a signed division undefined if the divisor is zero or if the result does not fit.</summary>
    private static Function CheckDivision(string name, int bits, long minimum) => new(name, [CheckDivisor, "arithmetic_overflow"], $$"""
        define internal void @safesharp_{{name}}(i{{bits}} %dividend, i{{bits}} %divisor) {
        entry:
          %is_zero = icmp eq i{{bits}} %divisor, 0
          call void @safesharp_check_divisor(i1 %is_zero)
          %is_minimum = icmp eq i{{bits}} %dividend, {{minimum}}
          %is_minus_one = icmp eq i{{bits}} %divisor, -1
          %overflows = and i1 %is_minimum, %is_minus_one
          br i1 %overflows, label %invalid, label %done
        invalid:
          call void @safesharp_fail_arithmetic_overflow()
          br label %invalid
        done:
          ret void
        }
        """);

    private sealed record Function(string Name, string[] Needs, string Text);
}

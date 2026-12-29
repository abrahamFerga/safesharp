namespace SafeSharp.MiddleEnd;

// The kinds of MIR nodes, with the numbers that they have in the file. src/SafeSharp.IR/Mir.cs describes what they mean.
internal enum TypeKind
{
    Void,
    Bool,
    Char,
    SByte,
    Byte,
    Int16,
    UInt16,
    Int32,
    UInt32,
    Int64,
    UInt64,
    Single,
    Double,
    String,
    Struct,
    Owner,
    Array,
    Nullable,
    Shared,
    SharedReference,
    ExclusiveReference,
    Hold,
    Slice,
}

internal enum LocalKind
{
    Return,
    Parameter,
    User,
    Temporary,
}

internal enum TrustedKind
{
    None,
    Parallel,
    Locked,
    LockedWithTest,
    Started,
}

internal enum ProjectionKind
{
    Referent,
    Field,
    Index,
    NonNull,
    As,
}

internal enum OperandKind
{
    Copy,
    Move,
    Integer,
    Floating,
    Bool,
    String,
    LineEnd,
    Zero,
    Null,
}

internal enum PieceKind
{
    Value,
    Elements,
    Slice,
}

internal enum BinaryOperator
{
    Add,
    Subtract,
    Multiply,
    Divide,
    Remainder,
    And,
    Or,
    Xor,
    ShiftLeft,
    ShiftRight,
    UnsignedShiftRight,
    Equal,
    NotEqual,
    LessThan,
    LessThanOrEqual,
    GreaterThan,
    GreaterThanOrEqual,
    AddChecked,
    SubtractChecked,
    MultiplyChecked,
}

internal enum UnaryOperator
{
    Negate,
    Not,
    Complement,
    SquareRoot,
    NegateChecked,
}

internal enum SystemFunction
{
    Listen,
    LocalPort,
    Accept,
    LockInput,
    UnlockInput,
    ArgumentCount,
    ArgumentUnit,
    VariableUnit,
    AreUnitsEqual,
    Exit,
    TickCount,
    Timestamp,
    TimestampFrequency,
    ProcessorCount,
    Connect,
    FinishWriting,
}

internal enum RvalueKind
{
    Use,
    Share,
    Join,
    Repeat,
    Binary,
    Unary,
    Convert,
    Construct,
    AllocateArray,
    NewArray,
    LengthOf,
    Borrow,
    LendNull,
    Hold,
    Take,
    IsNull,
    Wrap,
    Unwrap,
    ReadInput,
    RandomSeed,
    OpenFile,
    SystemCall,
    Transfer,
    IsClass,
    Upcast,
    Downcast,
    BorrowRange,
    ConstSlice,
}

internal enum StatementKind
{
    Assign,
    Replace,
    Check,
    Rebind,
    Write,
    WriteLineEnd,
    StorageDead,
    Drop,
    Close,
    Split,
}

internal enum TerminatorKind
{
    Goto,
    CondBranch,
    Call,
    Return,
    Fail,
}

internal enum Failure
{
    ArgumentOutOfRange,
    InvalidArgument,
    EmptyCollection,
    KeyNotFound,
    ArithmeticOverflow,
    NotANumber,
    NoResultValue,
    NoResultError,
    NoOptionValue,
    UnmatchedValue,
    InvalidFormat,
    Thrown,
}

internal static class Kinds
{
    public const int Types = 23;
    public const int Locals = 4;
    public const int Trusted = 5;
    public const int Projections = 5;
    public const int Operands = 9;
    public const int Pieces = 3;
    public const int BinaryOperators = 20;
    public const int UnaryOperators = 5;
    public const int SystemFunctions = 16;
    public const int Rvalues = 28;
    public const int Statements = 10;
    public const int Terminators = 5;
    public const int Failures = 12;
}

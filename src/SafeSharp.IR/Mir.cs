using System.Collections.Immutable;
using System.Globalization;

namespace SafeSharp.IR;

public readonly record struct LocalId(int Index)
{
    /// <summary>Local 0 always holds the return value.</summary>
    public static readonly LocalId Return = new(0);

    public override string ToString() => $"_{Index}";
}

public readonly record struct BlockId(int Index)
{
    public static readonly BlockId Entry = new(0);

    public override string ToString() => $"bb{Index}";
}

public readonly record struct MethodId(int Index);

/// <summary>Identifies a class or struct.</summary>
public readonly record struct ClassId(int Index);

/// <summary>Position of a field in its class or struct, in declaration order.</summary>
public readonly record struct FieldId(int Index);

public enum MirTypeKind
{
    Void,
    Bool,

    // Integers, from Char to UInt64.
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

    /// <summary>
    /// One share of characters that nothing can change, see ADR-0027. C# copies strings; here each copy is an owner that is
    /// released exactly once, and the characters are freed with the last share.
    /// </summary>
    String,

    /// <summary>A struct. What a copy of it means depends on its fields, see <see cref="SharedValues"/>.</summary>
    Struct,

    /// <summary>Unique ownership of one object of a class.</summary>
    Owner,

    /// <summary>Unique ownership of one array.</summary>
    Array,

    /// <summary>An owner of an object or array, or null.</summary>
    Nullable,

    /// <summary>
    /// One share of an object of a class with <see cref="MirClass.IsShared"/>, see ADR-0054. Nothing can change the object, and it is freed
    /// with the last share, as for a <see cref="String"/>.
    /// </summary>
    Shared,

    /// <summary>Reads a borrowed place.</summary>
    SharedReference,

    /// <summary>Reads and writes a borrowed place that nothing else can access meanwhile.</summary>
    ExclusiveReference,

    /// <summary>Keeps an owner in its place, without giving access to it.</summary>
    Hold,

    /// <summary>
    /// Elements that lie one after the other in an array, string or constant, see ADR-0050. It has no size of its own, so it only
    /// exists as what a reference refers to. Such a reference is a span: it has the address of the first element and their number.
    /// </summary>
    Slice,
}

/// <param name="Class">Meaningful only for <see cref="MirTypeKind.Struct"/>, <see cref="MirTypeKind.Owner"/> and <see cref="MirTypeKind.Shared"/>.</param>
/// <param name="Element">
/// The type of the elements of an array or slice, of the owner that can be null, or of the borrowed place of a reference. Null
/// for other kinds.
/// </param>
/// <param name="IsLent">
/// For a reference to an owner: whether it stands for the object itself, and not for the place of its owner, see ADR-0025.
/// Nothing can replace, move or take the owner through it. Such are <c>this</c> of a class and what a method lends.
/// </param>
public sealed record MirType(MirTypeKind Kind, ClassId Class = default, MirType? Element = null, bool IsLent = false)
{
    public static readonly MirType Void = new(MirTypeKind.Void);
    public static readonly MirType Bool = new(MirTypeKind.Bool);
    public static readonly MirType Char = new(MirTypeKind.Char);
    public static readonly MirType SByte = new(MirTypeKind.SByte);
    public static readonly MirType Byte = new(MirTypeKind.Byte);
    public static readonly MirType Int16 = new(MirTypeKind.Int16);
    public static readonly MirType UInt16 = new(MirTypeKind.UInt16);
    public static readonly MirType Int32 = new(MirTypeKind.Int32);
    public static readonly MirType UInt32 = new(MirTypeKind.UInt32);
    public static readonly MirType Int64 = new(MirTypeKind.Int64);
    public static readonly MirType UInt64 = new(MirTypeKind.UInt64);
    public static readonly MirType Single = new(MirTypeKind.Single);
    public static readonly MirType Double = new(MirTypeKind.Double);
    public static readonly MirType String = new(MirTypeKind.String);
    public static readonly MirType Hold = new(MirTypeKind.Hold);
    public static readonly MirType Int32Array = Array(Int32);

    public bool IsInteger => Kind is >= MirTypeKind.Char and <= MirTypeKind.UInt64;

    public bool IsFloating => Kind is MirTypeKind.Single or MirTypeKind.Double;

    public bool IsScalar => Kind == MirTypeKind.Bool || IsInteger || IsFloating;

    /// <summary>Whether reading a value leaves the original usable. A struct can have strings, see <see cref="SharedValues"/>.</summary>
    public bool IsCopy => IsScalar || Kind == MirTypeKind.Struct;

    /// <summary>Whether a new variable or field can start as zero or null.</summary>
    public bool HasDefault => IsScalar || Kind is MirTypeKind.Struct or MirTypeKind.Nullable;

    /// <summary>Whether a value is a string, of which each copy is a share of the same characters. It can be null if its type says so.</summary>
    public bool IsText => Kind == MirTypeKind.String || (IsNullable && Element == String);

    /// <summary>Whether a value is a share of an object that nothing can change, see ADR-0054. It can be null if its type says so.</summary>
    public bool IsSharedObject => Kind == MirTypeKind.Shared || (IsNullable && Element!.Kind == MirTypeKind.Shared);

    /// <summary>Whether a value is one of any number of shares, so that each copy of C# is another one: a string or a shared object.</summary>
    public bool IsCounted => IsText || IsSharedObject;

    /// <summary>
    /// Whether each value must be released or passed on exactly once: an owner of an object or array, or a share of a string or shared
    /// object. The same holds for a struct with such shares, which only <see cref="SharedValues"/> knows.
    /// </summary>
    public bool IsReleased => IsOwner || IsCounted;

    /// <summary>Whether a value is the only owner of an object of a class or of an array.</summary>
    public bool IsOwner => Kind is MirTypeKind.Owner or MirTypeKind.Array || (IsNullable && Element is { IsCounted: false });

    public bool IsNullable => Kind == MirTypeKind.Nullable;

    public bool IsReference => Kind is MirTypeKind.SharedReference or MirTypeKind.ExclusiveReference;

    /// <summary>Whether a value is a reference to a slice, which C# calls a span.</summary>
    public bool IsSpan => IsReference && Element is { Kind: MirTypeKind.Slice };

    /// <summary>Whether a local of the type has a loan, which lasts until the local ends.</summary>
    public bool IsLoan => IsReference || Kind == MirTypeKind.Hold;

    public bool IsSigned => Kind is MirTypeKind.SByte or MirTypeKind.Int16 or MirTypeKind.Int32 or MirTypeKind.Int64;

    /// <summary>The size of an integer.</summary>
    public int Bits => Kind switch
    {
        MirTypeKind.SByte or MirTypeKind.Byte => 8,
        MirTypeKind.Char or MirTypeKind.Int16 or MirTypeKind.UInt16 => 16,
        MirTypeKind.Int32 or MirTypeKind.UInt32 => 32,
        MirTypeKind.Int64 or MirTypeKind.UInt64 => 64,
        _ => throw new InvalidOperationException($"{this} is not an integer type."),
    };

    /// <summary>The type of the borrowed place of a reference.</summary>
    public MirType Referent => IsReference && Element is { } referent
        ? referent
        : throw new InvalidOperationException($"{this} is not a reference type.");

    public static MirType Struct(ClassId id) => new(MirTypeKind.Struct, id);

    public static MirType Owner(ClassId id) => new(MirTypeKind.Owner, id);

    public static MirType Shared(ClassId id) => new(MirTypeKind.Shared, id);

    public static MirType Array(MirType element) => new(MirTypeKind.Array, Element: element);

    /// <summary>A <c>Span</c> if it is exclusive, otherwise a <c>ReadOnlySpan</c>.</summary>
    public static MirType Span(MirType element, bool isExclusive) => Reference(new(MirTypeKind.Slice, Element: element), isExclusive);

    /// <param name="owner">An object, array or string.</param>
    public static MirType Nullable(MirType owner) => new(MirTypeKind.Nullable, Element: owner);

    public static MirType Reference(MirType referent, bool isExclusive, bool isLent = false) =>
        new(isExclusive ? MirTypeKind.ExclusiveReference : MirTypeKind.SharedReference, Element: referent, IsLent: isLent);

    public override string ToString() => Kind switch
    {
        MirTypeKind.Struct or MirTypeKind.Owner or MirTypeKind.Shared => $"{Kind}({Class.Index})",
        _ => Element is null ? Kind.ToString() : $"{(IsLent ? "Lent" : "")}{Kind}({Element})",
    };
}

public sealed record MirField(string Name, MirType Type);

/// <param name="IsStruct">A struct is a value; an object of a class has one owner.</param>
/// <param name="TypeParameter">
/// The name of the type parameter that the class stands for, in methods that are only checked, see ADR-0021. It is not a
/// part of any verified program.
/// </param>
/// <param name="IsResource">
/// Whether an object stands for something open of the system, whose handle is its first field, see ADR-0036. Only closing it frees
/// the object.
/// </param>
/// <param name="IsLock">
/// Whether several threads can use an object, see ADR-0038. Its first field is the content, which only <see cref="MirLockedCall"/>
/// reaches through a shared reference. The backend adds what the lock itself needs.
/// </param>
/// <param name="CanBeShared">For a resource: whether several threads can use it at once.</param>
/// <param name="IsDisposable">
/// For a resource: whether it has a method of the program for closing instead of a handle, see ADR-0058. Whoever closes it calls that
/// method before, so closing only frees the object.
/// </param>
/// <param name="IsShared">
/// Whether an object can have several owners, see ADR-0054. Its only field is the content. Every value of the class has the kind
/// <see cref="MirTypeKind.Shared"/>, and never <see cref="MirTypeKind.Owner"/>. The backend adds the number of the shares.
/// </param>
/// <param name="IsThread">For a resource: its handle is a thread, and closing it waits until the thread ends, see <see cref="MirStartedCall"/>.</param>
/// <param name="Implementers">
/// Null for a class or struct. Otherwise this is an interface, and these are the classes of which its objects can be, see ADR-0051.
/// Every object of one of them has the number of its class.
/// </param>
public sealed record MirClass(ClassId Id, string Name, ImmutableArray<MirField> Fields, bool IsStruct = false, string? TypeParameter = null, bool IsResource = false, bool IsLock = false, bool CanBeShared = false, bool IsDisposable = false, bool IsShared = false, bool IsThread = false, ImmutableArray<ClassId>? Implementers = null)
{
    /// <summary>The type of a value of the class or struct.</summary>
    public MirType Type => IsStruct ? MirType.Struct(Id) : IsShared ? MirType.Shared(Id) : MirType.Owner(Id);

    public bool IsInterface => Implementers is not null;
}

public enum MirLocalKind
{
    Return,
    Parameter,
    User,
    Temporary,
}

/// <param name="IsScoped">
/// For a reference parameter: whether the caller lends the place only for the call, so that the method cannot return a
/// reference to it. In C#, <c>scoped</c> and <c>out</c> parameters, and <c>this</c> of a struct, see ADR-0025.
/// </param>
public sealed record MirLocal(LocalId Id, MirType Type, MirLocalKind Kind, string? Name, bool IsScoped = false);

/// <summary>One step from a place to a part of it.</summary>
public abstract record MirProjection
{
    private MirProjection() { }

    /// <summary>From a reference to the borrowed place.</summary>
    public sealed record Referent : MirProjection
    {
        public static readonly Referent Instance = new();
    }

    /// <summary>From an object or struct to one of its fields.</summary>
    public sealed record Field(FieldId Id) : MirProjection;

    /// <summary>
    /// From an array, string or slice to one of its elements. Every use of the place checks the index against the length, so no
    /// MIR can express an unchecked access.
    /// </summary>
    /// <param name="Local">The local that holds the index.</param>
    public sealed record Index(LocalId Local) : MirProjection;

    /// <summary>
    /// From an owner that can be null to the object or array that it owns. Every use of the place checks for null, so no
    /// MIR can express an unchecked access.
    /// </summary>
    /// <param name="IsAsserted">
    /// Whether the source claims with <c>!</c> that there is an object, so that the compiler needs no proof. Not a part
    /// of the identity of the place.
    /// </param>
    /// <param name="IsReferenced">
    /// Whether a reference of a type without <c>?</c> refers to the object here. C# does not check for null when it takes
    /// a reference, also not after <c>!</c>, so this needs a proof. Not a part of the identity of the place; only messages
    /// use it.
    /// </param>
    /// <param name="IsTrusted">
    /// Whether the library says that there is an object, see ADR-0021. Only a bug of the library can make this wrong. Not a
    /// part of the identity of the place.
    /// </param>
    public sealed record NonNull(bool IsAsserted = false, bool IsReferenced = false, bool IsTrusted = false) : MirProjection
    {
        public bool Equals(NonNull? other) => other is not null;

        public override int GetHashCode() => 1;
    }

    /// <summary>
    /// From an owner of an interface type to the same object as one of its class, see ADR-0051. Every use of the place compares the
    /// class of the object, so no MIR can express an unchecked access.
    /// </summary>
    public sealed record As(ClassId Class) : MirProjection;
}

/// <summary>A storage location: a local, or a part of what the local holds, owns or refers to.</summary>
public readonly struct Place(LocalId root, ImmutableArray<MirProjection> path) : IEquatable<Place>
{
    private readonly ImmutableArray<MirProjection> _path = path;

    public Place(LocalId root)
        : this(root, [])
    {
    }

    public LocalId Root { get; } = root;

    public ImmutableArray<MirProjection> Path => _path.IsDefault ? [] : _path;

    public bool IsLocal => Path.IsEmpty;

    /// <summary>Whether the place is reached through the reference that the root holds.</summary>
    public bool IsReferent => Path is [MirProjection.Referent, ..];

    public IEnumerable<LocalId> Indexes => Path.OfType<MirProjection.Index>().Select(i => i.Local);

    /// <summary>Whether an access can end the program, because of an index, of null or of the class of an object.</summary>
    public bool IsChecked => Path.Any(p => p is MirProjection.Index or MirProjection.NonNull or MirProjection.As);

    public Place Referent() => new(Root, Path.Add(MirProjection.Referent.Instance));

    public Place Field(FieldId field) => new(Root, Path.Add(new MirProjection.Field(field)));

    public Place Element(LocalId index) => new(Root, Path.Add(new MirProjection.Index(index)));

    public Place NonNull(bool isAsserted = false, bool isReferenced = false, bool isTrusted = false) =>
        new(Root, Path.Add(new MirProjection.NonNull(isAsserted, isReferenced, isTrusted)));

    public Place As(ClassId type) => new(Root, Path.Add(new MirProjection.As(type)));

    /// <summary>The place that the first projections lead to.</summary>
    public Place Prefix(int length) => new(Root, Path[..length]);

    /// <summary>The place of the owner, if this is the object of an owner that can be null or that has an interface as its type.</summary>
    public Place WithoutNonNull() => Path is [.., MirProjection.NonNull or MirProjection.As] ? Prefix(Path.Length - 1).WithoutNonNull() : this;

    /// <summary>Whether this is the other place or a part of it. Elements are only the same if the index local is.</summary>
    public bool IsWithin(Place container) =>
        Root == container.Root && Path.Length >= container.Path.Length && Path.Take(container.Path.Length).SequenceEqual(container.Path);

    /// <summary>
    /// Whether this can be the other place or a part of it at run time. Two elements of the same array can be the same,
    /// whatever their index locals are.
    /// </summary>
    public bool MayBeWithin(Place container) =>
        Root == container.Root
        && Path.Length >= container.Path.Length
        && Path.Zip(container.Path).All(p => p.First == p.Second || p is (MirProjection.Index, MirProjection.Index));

    /// <summary>The place that has the same position in <paramref name="to"/> as this one has in <paramref name="from"/>.</summary>
    public Place Rebase(Place from, Place to) => IsWithin(from)
        ? new(to.Root, [.. to.Path, .. Path.Skip(from.Path.Length)])
        : throw new ArgumentException($"{this} is not within {from}.", nameof(from));

    public bool Equals(Place other) => Root == other.Root && Path.SequenceEqual(other.Path);

    public override bool Equals(object? obj) => obj is Place other && Equals(other);

    public override int GetHashCode() => Path.Aggregate(Root.GetHashCode(), HashCode.Combine);

    public static bool operator ==(Place left, Place right) => left.Equals(right);

    public static bool operator !=(Place left, Place right) => !left.Equals(right);

    public override string ToString() => Path.Aggregate(Root.ToString(), (text, projection) => projection switch
    {
        MirProjection.Referent => $"*{text}",
        MirProjection.Field field => $"{text}.{field.Id.Index}",
        MirProjection.Index index => $"{text}[{index.Local}]",
        MirProjection.NonNull nonNull => $"{text}{(nonNull.IsAsserted ? "!!" : "!")}{(nonNull.IsTrusted ? "trusted" : "")}",
        MirProjection.As { Class: var type } => $"({text} as {type.Index})",
        _ => throw new InvalidOperationException($"Unknown projection {projection}."),
    });
}

public abstract record MirOperand
{
    private MirOperand() { }

    /// <summary>
    /// Reads a value that can be copied. For a string or shared object, only as an operand of an operation that reads the characters or
    /// compares the object and is then done, because the copy is not a share.
    /// </summary>
    public sealed record Copy(Place Place) : MirOperand;

    /// <summary>
    /// Takes an owner or a string out of a local, which then has nothing. As an argument it can also pass a reference, whose loan
    /// then ends when the call returns.
    /// </summary>
    public sealed record Move(LocalId Source) : MirOperand;

    /// <param name="Value">In the range of the type; a ulong above the range of long has the same bits.</param>
    public sealed record ConstInteger(MirType Type, long Value) : MirOperand;

    public sealed record ConstFloating(MirType Type, double Value) : MirOperand;

    public sealed record ConstBool(bool Value) : MirOperand;

    public sealed record ConstString(string Value) : MirOperand;

    /// <summary>
    /// The string that ends a line, as Environment.NewLine of .NET on the target: "\r\n" on Windows and "\n" on Linux. MIR is
    /// the same for every target (ADR-0015).
    /// </summary>
    public sealed record LineEnd : MirOperand;

    /// <summary>A struct with every field zero.</summary>
    public sealed record ConstZero(MirType Type) : MirOperand;

    /// <summary>An owner without an object.</summary>
    public sealed record ConstNull(MirType Type) : MirOperand;

    public static MirOperand ConstInt32(int value) => new ConstInteger(MirType.Int32, value);

    /// <summary>Zero or null, for a type with <see cref="MirType.HasDefault"/>.</summary>
    public static MirOperand DefaultOf(MirType type) => type switch
    {
        { Kind: MirTypeKind.Bool } => new ConstBool(false),
        { IsInteger: true } => new ConstInteger(type, 0),
        { IsFloating: true } => new ConstFloating(type, 0),
        { Kind: MirTypeKind.Struct } => new ConstZero(type),
        { Kind: MirTypeKind.Nullable } => new ConstNull(type),
        _ => throw new InvalidOperationException($"{type} has no default value."),
    };
}

public enum MirBinaryOperator
{
    /// <summary>Two's-complement wrapping addition for integers.</summary>
    Add,

    /// <summary>Two's-complement wrapping subtraction for integers.</summary>
    Subtract,

    /// <summary>Two's-complement wrapping multiplication for integers.</summary>
    Multiply,

    /// <summary>For integers, a zero divisor or a result that does not fit ends the program.</summary>
    Divide,

    /// <inheritdoc cref="Divide"/>
    Remainder,
    And,
    Or,
    Xor,

    /// <summary>The right operand is an int, and only its lowest 5 or 6 bits count.</summary>
    ShiftLeft,

    /// <summary>Copies the sign bit for signed types. See <see cref="ShiftLeft"/>.</summary>
    ShiftRight,

    /// <summary>Shifts in zeros. See <see cref="ShiftLeft"/>.</summary>
    UnsignedShiftRight,
    Equal,
    NotEqual,
    LessThan,
    LessThanOrEqual,
    GreaterThan,
    GreaterThanOrEqual,

    /// <summary>Addition of integers. A result that does not fit ends the program, see ADR-0046.</summary>
    AddChecked,

    /// <inheritdoc cref="AddChecked"/>
    SubtractChecked,

    /// <inheritdoc cref="AddChecked"/>
    MultiplyChecked,
}

public enum MirUnaryOperator
{
    /// <summary>Two's-complement wrapping negation for integers.</summary>
    Negate,

    /// <summary>Of a bool.</summary>
    Not,

    /// <summary>Inverts every bit of an integer.</summary>
    Complement,

    /// <summary>Correctly rounded, of a double.</summary>
    SquareRoot,

    /// <summary>Negation of a signed integer. A result that does not fit ends the program, see ADR-0046.</summary>
    NegateChecked,
}

/// <summary>A part of a string that <see cref="MirRvalue.Join"/> creates. It only reads its source.</summary>
public abstract record MirPiece
{
    private MirPiece() { }

    /// <summary>The place of the characters, or null for a value.</summary>
    public virtual Place? Characters => null;

    public virtual ImmutableArray<MirOperand> Operands => [];

    /// <summary>The text that <see cref="MirStatement.Write"/> writes for a value.</summary>
    public sealed record Value(MirOperand Operand) : MirPiece
    {
        public override ImmutableArray<MirOperand> Operands => [Operand];
    }

    /// <summary>All characters of an array or slice, or none if there is no array.</summary>
    public sealed record Elements(Place Array) : MirPiece
    {
        public override Place? Characters => Array;
    }

    /// <summary>Some characters of a string, array or slice. The program ends if they are not all there.</summary>
    public sealed record Slice(Place Source, MirOperand Start, MirOperand Length) : MirPiece
    {
        public override Place? Characters => Source;

        public override ImmutableArray<MirOperand> Operands => [Start, Length];
    }
}

/// <summary>What <see cref="MirRvalue.SystemCall"/> can ask for.</summary>
public enum MirSystemFunction
{
    /// <summary>
    /// IPv4 address with its first number in the lowest byte, port, or 0 for any, and time limit in milliseconds. Gives the handle of a
    /// listener.
    /// </summary>
    Listen,

    /// <summary>Handle of a listener. Gives its port.</summary>
    LocalPort,

    /// <summary>Handle of a listener, and time limit. Gives the handle of the next connection, which has the same limit.</summary>
    Accept,

    /// <summary>From now on, no other thread can read the standard input. Gives nothing useful.</summary>
    LockInput,

    /// <inheritdoc cref="LockInput"/>
    UnlockInput,

    /// <summary>The number of arguments of the program, without its name, see ADR-0045.</summary>
    ArgumentCount,

    /// <summary>
    /// Number of an argument, and a position. Gives the unit there, which is a byte of UTF-8 on Linux and a unit of UTF-16 on Windows,
    /// or -1 at the end. Nothing may ask for a position after the end: the system only says where it is by a zero there.
    /// </summary>
    ArgumentUnit,

    /// <summary>
    /// An entry of the environment, and a position, as for <see cref="ArgumentUnit"/>. The first entry is 0. The next one is one more on
    /// Linux, and on Windows the number of units further that the entry has, and one more. Gives -2 if there is no such entry.
    /// </summary>
    VariableUnit,

    /// <summary>Two units of UTF-16. Gives 1 if the names of variables of the environment make no difference between them, and otherwise 0.</summary>
    AreUnitsEqual,

    /// <summary>Exit status. Ends the program at once.</summary>
    Exit,

    /// <summary>Milliseconds since the computer started.</summary>
    TickCount,

    /// <summary>A clock that never goes back.</summary>
    Timestamp,

    /// <summary>The steps of <see cref="Timestamp"/> in a second.</summary>
    TimestampFrequency,

    /// <summary>The number of processors that the program can use, at least 1.</summary>
    ProcessorCount,

    /// <summary>Address and port of another program, and time limit, as for <see cref="Listen"/>. Gives the handle of the connection.</summary>
    Connect,

    /// <summary>Handle of a connection. Tells the other side that nothing more comes.</summary>
    FinishWriting,
}

public abstract record MirRvalue
{
    private MirRvalue() { }

    public sealed record Use(MirOperand Operand) : MirRvalue;

    /// <summary>Another share of the string or shared object in a place, which keeps its own. Every copy of one in C# is one.</summary>
    public sealed record Share(Place Place) : MirRvalue;

    /// <summary>
    /// A new string with one share, from the texts of the pieces in their order. Ends the program if a slice is not inside its
    /// source, or if the string would be longer than one of .NET can be.
    /// </summary>
    public sealed record Join(ImmutableArray<MirPiece> Pieces) : MirRvalue;

    /// <summary>A new string that has the same character <paramref name="Count"/> times. A negative count ends the program.</summary>
    public sealed record Repeat(MirOperand Character, MirOperand Count) : MirRvalue;

    /// <summary>The operands have the same type, except for shifts.</summary>
    public sealed record Binary(MirBinaryOperator Operator, MirOperand Left, MirOperand Right) : MirRvalue;

    public sealed record Unary(MirUnaryOperator Operator, MirOperand Operand) : MirRvalue;

    /// <summary>
    /// Converts between numeric types. Integers are truncated or extended; a floating-point number that is out of the
    /// range of the integer becomes the nearest one, and NaN becomes zero.
    /// </summary>
    /// <param name="IsChecked">Only to an integer: whether a number that does not fit, or NaN, ends the program instead, see ADR-0046.</param>
    public sealed record Convert(MirOperand Operand, MirType Type, bool IsChecked = false) : MirRvalue;

    /// <summary>A new object or struct with the given value for every field.</summary>
    public sealed record Construct(ClassId Class, ImmutableArray<MirOperand> Fields) : MirRvalue;

    /// <summary>
    /// A new array with every element zero, or the empty string if its elements are strings that are never null. A negative or excessive
    /// length ends the program.
    /// </summary>
    public sealed record AllocateArray(MirType Element, MirOperand Length) : MirRvalue;

    /// <summary>
    /// A new array with these elements, possibly none. It is the only way in which a program gets an array of strings that are never
    /// null, see ADR-0027. The library also creates them empty, see ADR-0043.
    /// </summary>
    public sealed record NewArray(MirType Element, ImmutableArray<MirOperand> Elements) : MirRvalue;

    /// <summary>
    /// The number of elements of an array or slice, or of characters of a string. That of a slice is in the reference to it, so
    /// a loan of the elements does not matter.
    /// </summary>
    public sealed record LengthOf(Place Place) : MirRvalue;

    /// <summary>
    /// A reference to a place. It starts a loan of that place, see ADR-0006 and ADR-0009. The reference local that
    /// receives it identifies the loan.
    /// </summary>
    /// <param name="IsWidened">
    /// Whether the reference is one to an owner that can be null, although the place always has one. Only a shared or lent
    /// reference can be, because nothing can store null through it.
    /// </param>
    /// <param name="IsLent">Whether the reference stands for the object, see <see cref="MirType.IsLent"/>.</param>
    /// <param name="Interface">
    /// If not null, the reference is one to an owner of this interface, although the place has one of a class. Only a shared or lent
    /// reference can be, because nothing can store an object of another class through it, see ADR-0051.
    /// </param>
    public sealed record Borrow(Place Place, bool IsExclusive, bool IsWidened = false, bool IsLent = false, ClassId? Interface = null) : MirRvalue;

    /// <summary>
    /// A lent reference to a place that always holds null, for a method that lends an object or null, see ADR-0025. It
    /// starts no loan.
    /// </summary>
    /// <param name="Referent">An owner that can be null.</param>
    public sealed record LendNull(MirType Referent, bool IsExclusive) : MirRvalue;

    /// <summary>
    /// A reference to elements that lie one after the other in an array, string or slice, see ADR-0050. It starts a loan of the
    /// whole place, as <see cref="Borrow"/> does. The program ends if they are not all there.
    /// </summary>
    /// <param name="Start">The position of the first element, or null for 0.</param>
    /// <param name="Length">The number of elements, or null for all from the start.</param>
    public sealed record BorrowRange(Place Source, MirOperand? Start, MirOperand? Length, bool IsExclusive) : MirRvalue
    {
        public IEnumerable<MirOperand> Bounds => new[] { Start, Length }.OfType<MirOperand>();
    }

    /// <summary>
    /// A reference to constant elements, which are a part of the program. It starts no loan. An exclusive one has no elements.
    /// </summary>
    public sealed record ConstSlice(MirType Element, ImmutableArray<MirOperand> Elements, bool IsExclusive) : MirRvalue;

    /// <summary>
    /// A loan that keeps an owner in its place, while C# has already loaded it. It forbids everything that could move or
    /// replace the owner, but not changes inside the object or array.
    /// </summary>
    public sealed record Hold(Place Place) : MirRvalue
    {
        /// <summary>
        /// Whether a change of the other place can move or replace the owner. A change of any element of an array on the
        /// way to the owner can, because its index can be the same, see ADR-0026.
        /// </summary>
        public bool Forbids(Place changed) => Place.MayBeWithin(changed.WithoutNonNull());
    }

    /// <summary>Takes the owner out of a part of a place that can be null, and leaves null there.</summary>
    public sealed record Take(Place Place) : MirRvalue;

    /// <summary>Whether a place that can be null is.</summary>
    public sealed record IsNull(Place Place) : MirRvalue;

    /// <summary>The same owner with a type that can be null.</summary>
    public sealed record Wrap(LocalId Source) : MirRvalue;

    /// <summary>The same owner with a type that cannot be null. Null ends the program.</summary>
    /// <param name="IsTrusted">See <see cref="MirProjection.NonNull"/>.</param>
    public sealed record Unwrap(LocalId Source, bool IsTrusted = false) : MirRvalue;

    /// <summary>Whether an owner of an interface type has an object of a class. False for null, see ADR-0051.</summary>
    public sealed record IsClass(Place Place, ClassId Class) : MirRvalue;

    /// <summary>The same owner with an interface as its type. It can be null if the source can.</summary>
    public sealed record Upcast(LocalId Source, ClassId Interface) : MirRvalue;

    /// <summary>The same owner of an interface type as one of its class. Another class ends the program.</summary>
    public sealed record Downcast(LocalId Source, ClassId Class) : MirRvalue;

    /// <summary>The next character of the input as an int, or -1 at its end.</summary>
    /// <param name="IsPeek">The next byte, which stays there.</param>
    public sealed record ReadInput(bool IsPeek = false) : MirRvalue;

    /// <summary>A random number that stays the same while the program runs. Only the library uses it, for hashes, see ADR-0033.</summary>
    public sealed record RandomSeed : MirRvalue;

    /// <summary>
    /// Opens a file and gives its handle, or the negated error code of the system. Only the library uses it, see ADR-0036.
    /// </summary>
    /// <param name="Path">An array of bytes: the path as the system expects it, with a character of zero at the end.</param>
    /// <param name="IsNew">Whether to write a file, without what it had, instead of reading one.</param>
    public sealed record OpenFile(Place Path, bool IsNew) : MirRvalue;

    /// <summary>
    /// Asks the system for something with numbers only. Gives an <c>Int64</c>, which is the negated error code of the system if it is
    /// negative. Only the library uses it, see ADR-0037.
    /// </summary>
    public sealed record SystemCall(MirSystemFunction Function, ImmutableArray<MirOperand> Arguments) : MirRvalue;

    /// <summary>
    /// Reads bytes from a file or connection into a part of an array, or writes them. Gives their number, or the negated error code of the
    /// system. The program ends if the part is not inside the array.
    /// </summary>
    public sealed record Transfer(MirOperand Handle, Place Buffer, MirOperand Start, MirOperand Count, bool IsWrite) : MirRvalue;
}

public abstract record MirStatement
{
    private MirStatement() { }

    /// <param name="Span">The source of an access to a variable, for ownership and borrowing diagnostics.</param>
    public sealed record Assign(Place Destination, MirRvalue Value, SourceSpan? Span = null) : MirStatement;

    /// <summary>
    /// Stores an owner or a string in a field or behind a reference, and releases the one that was there. Such a place can always have
    /// one, so a plain assignment to it would leak.
    /// </summary>
    public sealed record Replace(Place Destination, MirOperand Value, SourceSpan? Span = null) : MirStatement;

    /// <summary>
    /// Checks the indexes and the owners on the way to a place without accessing it, where C# checks them before
    /// evaluating more.
    /// </summary>
    public sealed record Check(Place Place, SourceSpan? Span = null) : MirStatement;

    /// <summary>
    /// Lets a reference refer to a part of what it refers to now. Its loan stays the same, because it already covers that
    /// part.
    /// </summary>
    /// <param name="Place">A place behind the same reference.</param>
    public sealed record Rebind(LocalId Reference, Place Place, SourceSpan? Span = null) : MirStatement;

    /// <summary>
    /// Binds two exclusive references to the elements of an array or slice before and from a position. Each starts a loan of the
    /// whole place. This is the only way to two exclusive references into one array, and correct because they have no element in
    /// common, see ADR-0050. The program ends if the position is not inside or at the end.
    /// </summary>
    public sealed record Split(LocalId First, LocalId Second, Place Source, MirOperand Position, SourceSpan? Span = null) : MirStatement;

    /// <summary>
    /// Writes values to the standard output as text. Nothing is written if a character of one of them has no representation there.
    /// </summary>
    public sealed record Write(params ImmutableArray<MirOperand> Values) : MirStatement
    {
        /// <summary>Whether to write to the standard error instead, see ADR-0045.</summary>
        public bool IsError { get; init; }
    }

    /// <summary>
    /// Writes the end of a line to the standard output, see <see cref="MirOperand.LineEnd"/>.
    /// </summary>
    public sealed record WriteLineEnd : MirStatement
    {
        /// <inheritdoc cref="Write.IsError"/>
        public bool IsError { get; init; }
    }

    /// <summary>
    /// The scope of an owner, string or reference ends, and with it the loan of the reference. For owners and strings, it is only present
    /// before ownership analysis, which replaces it with a drop or with nothing.
    /// </summary>
    public sealed record StorageDead(LocalId Local) : MirStatement;

    /// <summary>
    /// Frees the object or array that the local owns, if any, and everything that this owns in turn. For a string, releases the
    /// share of the local.
    /// </summary>
    public sealed record Drop(LocalId Owner) : MirStatement;

    /// <summary>
    /// Closes the resource that the local owns, if any, and frees its object, see ADR-0036. Nothing else frees one, so the source
    /// says where each is closed.
    /// </summary>
    /// <param name="Span">The declaration that closes the variable.</param>
    public sealed record Close(LocalId Owner, SourceSpan? Span = null) : MirStatement;
}

/// <summary>Why the library ends a program. Failures of the language itself belong to the operations that can fail.</summary>
public enum MirFailure
{
    ArgumentOutOfRange,
    InvalidArgument,
    EmptyCollection,
    KeyNotFound,
    ArithmeticOverflow,
    NotANumber,

    /// <summary><c>Unwrap</c> of a result with an error, see ADR-0028.</summary>
    NoResultValue,

    /// <summary><c>UnwrapErr</c> of a result with a value.</summary>
    NoResultError,

    /// <summary><c>Unwrap</c> of an option without a value.</summary>
    NoOptionValue,

    /// <summary>A <c>switch</c> expression over an empty union, see ADR-0039.</summary>
    UnmatchedValue,

    /// <summary>A text that is not a number or a bool, see ADR-0043.</summary>
    InvalidFormat,

    /// <summary>A <c>throw</c>, see ADR-0046. The code before has written the whole message, so this adds nothing to it.</summary>
    Thrown,
}

public abstract record MirTerminator
{
    private MirTerminator() { }

    public sealed record Goto(BlockId Target) : MirTerminator;

    public sealed record CondBranch(MirOperand Condition, BlockId IfTrue, BlockId IfFalse) : MirTerminator;

    /// <summary>Calls a method; <see cref="Destination"/> is null exactly when the callee returns void.</summary>
    public sealed record Call(
        MethodId Callee,
        ImmutableArray<MirOperand> Arguments,
        Place? Destination,
        BlockId Next,
        SourceSpan? Span) : MirTerminator;

    /// <summary>Returns the value held by <see cref="LocalId.Return"/>, if the method is not void.</summary>
    public sealed record Return : MirTerminator;

    /// <summary>Ends the program with a message. Nothing is freed, and no block follows.</summary>
    public sealed record Fail(MirFailure Reason) : MirTerminator
    {
        /// <summary>The place in the program that the message names.</summary>
        public SourceSpan? Span { get; init; }
    }

    public IEnumerable<BlockId> Successors => this switch
    {
        Goto g => [g.Target],
        CondBranch b => [b.IfTrue, b.IfFalse],
        Call c => [c.Next],
        Return or Fail => [],
        _ => throw new InvalidOperationException($"Unknown terminator {GetType().Name}."),
    };
}

/// <summary>
/// What a method for threads does, see ADR-0038. The library has one for each, and no program can write another. For whoever
/// calls it, it is a method like all others, and its signature says everything that matters.
/// </summary>
public abstract record MirTrustedBody(MethodId Target);

/// <summary>
/// A method with an <c>Int32</c> and two shared references. Calls the target with the first reference, a number from 0, and the second
/// one, so many times at once as the integer says, each on a thread of its own, and returns when all have ended.
/// </summary>
public sealed record MirParallelCall(MethodId Target) : MirTrustedBody(Target);

/// <summary>
/// A method that takes an object and gives a new one of a class with <see cref="MirClass.IsThread"/>, see ADR-0056. Starts a thread that
/// calls the target with the object, which is from then on the only one that has it. The result has the handle of the thread. Nothing
/// else creates such an object or reaches its handle, because the runtime trusts it.
/// </summary>
public sealed record MirStartedCall(MethodId Target) : MirTrustedBody(Target);

/// <summary>
/// A method with a shared reference to a lock and an exclusive one to something else. Calls the target with the second one and an
/// exclusive reference to the content of the lock, while no other thread can do the same.
/// </summary>
/// <param name="Test">
/// If not null, this method gets the same references first, but the one to the content is shared, and gives a <c>Bool</c>. While it is
/// false, waits until another call has changed the content.
/// </param>
public sealed record MirLockedCall(MethodId Target, MethodId? Test = null) : MirTrustedBody(Target);

public sealed record MirBlock(ImmutableArray<MirStatement> Statements, MirTerminator Terminator);

/// <param name="Name">Unique within a program: containing type, method name and parameter types.</param>
/// <param name="ReturnType">
/// A value, or a reference that refers to a place behind one of the reference parameters that are not scoped, see ADR-0025.
/// </param>
/// <param name="Trusted">What the backend does instead of the code of the method, or null. The code then only ends the program.</param>
public sealed record MirMethod(
    MethodId Id,
    string Name,
    MirType ReturnType,
    int ParameterCount,
    ImmutableArray<MirLocal> Locals,
    ImmutableArray<MirBlock> Blocks,
    MirTrustedBody? Trusted = null)
{
    /// <summary>
    /// Whether the method belongs to the library. A failure in it names the place in the program that called the library, see ADR-0046.
    /// </summary>
    public bool IsOfLibrary { get; init; }
}

/// <param name="Path">As the spans have it.</param>
/// <param name="Name">What a message calls the file: a path relative to the folder that all files have in common, with '/'.</param>
public sealed record MirSourceFile(string Path, string Name)
{
    /// <summary>Every message of a failure starts with this, and then with the place, if there is one.</summary>
    public const string MessageStart = "safesharp: ";

    /// <summary>The most bytes of a name in UTF-8. The runtime has a buffer for the whole message.</summary>
    public const int MaxNameLength = 286;

    /// <summary>What a message says about a place, such as <c>Program.cs:12: </c>, or nothing if it cannot name it.</summary>
    public static string Place(ImmutableArray<MirSourceFile> files, SourceSpan? span) =>
        span is not null && files.FirstOrDefault(f => f.Path == span.File) is { } file
            ? string.Create(CultureInfo.InvariantCulture, $"{file.Name}:{span.StartLine}: ")
            : "";
}

public sealed record MirProgram(ImmutableArray<MirClass> Classes, ImmutableArray<MirMethod> Methods, MethodId EntryPoint)
{
    /// <summary>The files that messages of the running program can name. A place in another file has no name there.</summary>
    public ImmutableArray<MirSourceFile> Files { get; init; } = [];
}

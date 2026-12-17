using System.Collections.Immutable;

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

public readonly record struct ClassId(int Index);

/// <summary>Position of a field in its class, in declaration order.</summary>
public readonly record struct FieldId(int Index);

public enum MirTypeKind
{
    Void,
    Int32,
    Bool,

    /// <summary>Unique ownership of one object of a class.</summary>
    Owner,

    /// <summary>Unique ownership of one array of ints.</summary>
    Array,

    /// <summary>Reads a borrowed scalar.</summary>
    SharedReference,

    /// <summary>Reads and writes a borrowed scalar that nothing else can access meanwhile.</summary>
    ExclusiveReference,
}

/// <param name="Class">The class of the owned object; meaningful only for <see cref="MirTypeKind.Owner"/>.</param>
/// <param name="ReferentKind">The type of the borrowed scalar; meaningful only for references.</param>
public readonly record struct MirType(MirTypeKind Kind, ClassId Class = default, MirTypeKind ReferentKind = MirTypeKind.Void)
{
    public static readonly MirType Void = new(MirTypeKind.Void);
    public static readonly MirType Int32 = new(MirTypeKind.Int32);
    public static readonly MirType Bool = new(MirTypeKind.Bool);
    public static readonly MirType Int32Array = new(MirTypeKind.Array);

    public bool IsScalar => Kind is MirTypeKind.Int32 or MirTypeKind.Bool;

    /// <summary>Whether a value owns heap memory: an object of a class or an array.</summary>
    public bool IsOwner => Kind is MirTypeKind.Owner or MirTypeKind.Array;

    public bool IsReference => Kind is MirTypeKind.SharedReference or MirTypeKind.ExclusiveReference;

    public MirType Referent => new(ReferentKind);

    public static MirType Owner(ClassId id) => new(MirTypeKind.Owner, id);

    public static MirType Reference(MirType referent, bool isExclusive) =>
        new(isExclusive ? MirTypeKind.ExclusiveReference : MirTypeKind.SharedReference, ReferentKind: referent.Kind);

    public override string ToString() =>
        Kind == MirTypeKind.Owner ? $"Owner({Class.Index})" : IsReference ? $"{Kind}({ReferentKind})" : Kind.ToString();
}

public sealed record MirField(string Name, MirType Type);

public sealed record MirClass(ClassId Id, string Name, ImmutableArray<MirField> Fields);

public enum MirLocalKind
{
    Return,
    Parameter,
    User,
    Temporary,
}

public sealed record MirLocal(LocalId Id, MirType Type, MirLocalKind Kind, string? Name);

/// <summary>
/// A storage location: a whole local, a field or array element that the local owns, or the scalar that it refers to.
/// </summary>
/// <param name="Index">
/// The local that holds the index of an element. Every use of the place checks it against the length, so no MIR can
/// express an unchecked access.
/// </param>
public readonly record struct Place(LocalId Root, FieldId? Field = null, bool IsReferent = false, LocalId? Index = null)
{
    /// <summary>Whether the place is in the memory that the local owns.</summary>
    public bool IsOwned => Field is not null || Index is not null;

    public override string ToString() =>
        $"{(IsReferent ? "*" : "")}{Root}{(Field is { } field ? $".{field.Index}" : "")}{(Index is { } index ? $"[{index}]" : "")}";
}

public abstract record MirOperand
{
    private MirOperand() { }

    /// <summary>Reads a scalar.</summary>
    public sealed record Copy(Place Place) : MirOperand;

    /// <summary>
    /// Takes ownership out of a local, which then owns nothing. As an argument it can also pass a reference, whose loan
    /// then ends when the call returns.
    /// </summary>
    public sealed record Move(LocalId Source) : MirOperand;

    public sealed record ConstInt32(int Value) : MirOperand;

    public sealed record ConstBool(bool Value) : MirOperand;
}

public enum MirBinaryOperator
{
    /// <summary>Two's-complement wrapping addition.</summary>
    Add,

    /// <summary>Two's-complement wrapping subtraction.</summary>
    Subtract,

    /// <summary>Two's-complement wrapping multiplication.</summary>
    Multiply,
    Equal,
    NotEqual,
    LessThan,
    LessThanOrEqual,
    GreaterThan,
    GreaterThanOrEqual,
}

public enum MirUnaryOperator
{
    /// <summary>Two's-complement wrapping negation.</summary>
    Negate,
    Not,
}

public abstract record MirRvalue
{
    private MirRvalue() { }

    public sealed record Use(MirOperand Operand) : MirRvalue;

    public sealed record Binary(MirBinaryOperator Operator, MirOperand Left, MirOperand Right) : MirRvalue;

    public sealed record Unary(MirUnaryOperator Operator, MirOperand Operand) : MirRvalue;

    /// <summary>A new object with every field zero.</summary>
    public sealed record Allocate(ClassId Class) : MirRvalue;

    /// <summary>A new array of ints with every element zero. A negative or excessive length ends the program.</summary>
    public sealed record AllocateArray(MirOperand Length) : MirRvalue;

    /// <summary>The number of elements of an array.</summary>
    public sealed record ArrayLength(LocalId Array) : MirRvalue;

    /// <summary>
    /// A reference to a scalar variable, field or element. It starts a loan of the whole root variable, see ADR-0006. The
    /// reference local that receives it identifies the loan.
    /// </summary>
    public sealed record Borrow(Place Place, bool IsExclusive) : MirRvalue;
}

public abstract record MirStatement
{
    private MirStatement() { }

    /// <param name="Span">The source of an access to a variable, for ownership and borrowing diagnostics.</param>
    public sealed record Assign(Place Destination, MirRvalue Value, SourceSpan? Span = null) : MirStatement;

    /// <summary>
    /// The scope of an owner or reference ends, and with it the loan of the reference. For owners, it is only present
    /// before ownership analysis, which replaces it with a drop or with nothing.
    /// </summary>
    public sealed record StorageDead(LocalId Local) : MirStatement;

    /// <summary>Frees the object or array that the local owns.</summary>
    public sealed record Drop(LocalId Owner) : MirStatement;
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

    public IEnumerable<BlockId> Successors => this switch
    {
        Goto g => [g.Target],
        CondBranch b => [b.IfTrue, b.IfFalse],
        Call c => [c.Next],
        Return => [],
        _ => throw new InvalidOperationException($"Unknown terminator {GetType().Name}."),
    };
}

public sealed record MirBlock(ImmutableArray<MirStatement> Statements, MirTerminator Terminator);

/// <param name="Name">Unique within a program: containing type, method name and parameter types.</param>
public sealed record MirMethod(
    MethodId Id,
    string Name,
    MirType ReturnType,
    int ParameterCount,
    ImmutableArray<MirLocal> Locals,
    ImmutableArray<MirBlock> Blocks);

public sealed record MirProgram(ImmutableArray<MirClass> Classes, ImmutableArray<MirMethod> Methods, MethodId EntryPoint);

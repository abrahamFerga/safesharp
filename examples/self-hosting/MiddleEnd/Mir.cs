using System.Collections.Generic;

namespace SafeSharp.MiddleEnd;

// A program in MIR. A node that contains others has the numbers of the first and how many there are: the nodes of each kind
// are in one list, and those that belong together stand together. So every node is a value, and lists need no owners.
// Strings and types are numbers too, and equal ones have equal numbers. -1 stands for none.
internal sealed class Mir
{
    public List<string> Strings = new();
    public List<TypeInfo> Types = new();
    public List<ClassInfo> Classes = new();
    public List<FieldInfo> Fields = new();
    public List<MethodInfo> Methods = new();
    public List<LocalInfo> Locals = new();
    public List<Block> Blocks = new();
    public List<Statement> Statements = new();
    public List<Operand> Operands = new();
    public List<Piece> Pieces = new();
    public List<Projection> Projections = new();
    public List<Span> Spans = new();
    public int EntryPoint;
}

internal struct TypeInfo
{
    public TypeKind Kind;
    public int Class;
    public int Element;
    public bool IsLent;
}

internal struct ClassInfo
{
    public int Id;
    public int Name;
    public int TypeParameter;
    public bool IsStruct;
    public bool IsResource;
    public bool IsLock;
    public bool CanBeShared;
    public int FirstField;
    public int FieldCount;
}

internal struct FieldInfo
{
    public int Name;
    public int Type;
}

internal struct MethodInfo
{
    public int Id;
    public int Name;
    public int ReturnType;
    public int ParameterCount;
    public int FirstLocal;
    public int LocalCount;
    public TrustedKind Trusted;
    public int Target;
    public int Test;
    public int FirstBlock;
    public int BlockCount;
}

internal struct LocalInfo
{
    public int Id;
    public int Type;
    public LocalKind Kind;
    public int Name;
    public bool IsScoped;
}

// A block with its terminator. The numbers of blocks in it count from the first block of the method.
internal struct Block
{
    public int FirstStatement;
    public int StatementCount;
    public TerminatorKind Kind;

    // Of a goto, a branch that is taken, and a call.
    public int Next;

    // Of a branch that is not taken.
    public int Otherwise;
    public int Callee;

    // The condition of a branch, or the arguments of a call.
    public int FirstOperand;
    public int OperandCount;
    public bool HasDestination;
    public Place Destination;
    public Failure Failure;
    public int Span;
}

internal struct Place
{
    public int Root;
    public int First;
    public int Count;
}

internal struct Projection
{
    public ProjectionKind Kind;

    // A field, or the local that has an index.
    public int Id;
    public bool IsAsserted;
    public bool IsReferenced;
    public bool IsTrusted;
}

internal struct Operand
{
    public OperandKind Kind;

    // Of a copy. For a move, only the root has a meaning.
    public Place Place;

    // Of an integer, a floating-point number, zero and null.
    public int Type;

    // An integer, the bits of a floating-point number, 1 for true, or the number of a string.
    public long Value;
}

internal struct Piece
{
    public PieceKind Kind;
    public Place Characters;
    public int FirstOperand;
    public int OperandCount;
}

internal struct Rvalue
{
    public RvalueKind Kind;

    // For Wrap and Unwrap, the root is the source.
    public Place Place;
    public int FirstOperand;
    public int OperandCount;
    public int FirstPiece;
    public int PieceCount;

    // The type of a conversion, of elements, or of what a reference to nothing refers to.
    public int Type;

    // An operator, a class or a function of the system.
    public int Code;

    // IsExclusive, IsPeek, IsNew, IsWrite, or IsTrusted.
    public bool Flag;
    public bool IsWidened;
    public bool IsLent;
}

// Of a Replace, the value is a Use. A Write has its operands in the value.
internal struct Statement
{
    public StatementKind Kind;

    // What is assigned, replaced, checked, or bound to a reference.
    public Place Place;
    public Rvalue Value;

    // The local that ends, is freed, is closed or gets another place.
    public int Local;
    public int Span;
}

internal struct Span
{
    public int File;
    public int StartLine;
    public int StartColumn;
    public int EndLine;
    public int EndColumn;
}

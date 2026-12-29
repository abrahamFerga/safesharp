using System.Collections.Generic;

namespace SafeSharp.MiddleEnd;

// A program in MIR. A node that contains others has the numbers of the first and how many there are: the nodes of each kind
// are in one list, and those that belong together stand together. So every node is a value, and lists need no owners.
// Strings and types are numbers too, and equal ones have equal numbers. -1 stands for none.
internal sealed class Mir
{
    // The numbers of types without parts are the numbers of their kinds, except for this one.
    public const int HoldType = (int)TypeKind.String + 1;

    public List<string> Strings = new();
    public List<TypeInfo> Types = new();
    public List<ClassInfo> Classes = new();
    public List<FieldInfo> Fields = new();

    // The classes behind interfaces.
    public List<int> Implementers = new();
    public List<MethodInfo> Methods = new();
    public List<LocalInfo> Locals = new();
    public List<Block> Blocks = new();
    public List<Statement> Statements = new();
    public List<Operand> Operands = new();
    public List<Piece> Pieces = new();
    public List<Projection> Projections = new();
    public List<Span> Spans = new();
    public int EntryPoint;

    // The files that messages of the running program can name.
    public List<SourceFile> Files = new();

    private readonly Dictionary<TypeInfo, int> _typeIds = new();
    private readonly HashSet<int> _structsWithText = new();
    private readonly HashSet<int> _structsWithOwner = new();
    private readonly HashSet<int> _resources = new();

    public Mir()
    {
        for (int kind = (int)TypeKind.Void; kind <= (int)TypeKind.String; kind++)
        {
            var type = new TypeInfo { Kind = (TypeKind)kind, Element = -1 };
            _typeIds.Add(type, Types.Count);
            Types.Add(type);
        }

        var hold = new TypeInfo { Kind = TypeKind.Hold, Element = -1 };
        _typeIds.Add(hold, Types.Count);
        Types.Add(hold);

        // For Behind and NonNull.
        Projections.Add(new Projection { Kind = ProjectionKind.Referent });
        Projections.Add(new Projection { Kind = ProjectionKind.NonNull });
    }

    public int Intern(TypeInfo type)
    {
        if (_typeIds.TryGetValue(type, out int known))
        {
            return known;
        }

        _typeIds.Add(type, Types.Count);
        Types.Add(type);
        return Types.Count - 1;
    }

    public int TypeOfClass(TypeKind kind, int type) => Intern(new TypeInfo { Kind = kind, Class = type, Element = -1 });

    // The type of an owner of a class that can be behind an interface, or -1. The reader has added it.
    public int BehindInterface(int type) =>
        _typeIds.TryGetValue(new TypeInfo { Kind = TypeKind.Owner, Class = type, Element = -1 }, out int known) ? known : -1;

    public int TypeWith(TypeKind kind, int element) => Intern(new TypeInfo { Kind = kind, Element = element });

    public int Reference(int referent, bool isExclusive, bool isLent) => Intern(new TypeInfo
    {
        Kind = isExclusive ? TypeKind.ExclusiveReference : TypeKind.SharedReference,
        Element = referent,
        IsLent = isLent,
    });

    public TypeKind KindOf(int type) => Types[type].Kind;

    public int ElementOf(int type) => Types[type].Element;

    public static bool IsIntegerKind(TypeKind kind) => kind is >= TypeKind.Char and <= TypeKind.UInt64;

    public bool IsInteger(int type) => IsIntegerKind(KindOf(type));

    public bool IsFloating(int type) => KindOf(type) is TypeKind.Single or TypeKind.Double;

    public bool IsScalar(int type) => KindOf(type) == TypeKind.Bool || IsInteger(type) || IsFloating(type);

    public bool HasDefault(int type) => IsScalar(type) || KindOf(type) is TypeKind.Struct or TypeKind.Nullable;

    public bool IsNullable(int type) => KindOf(type) == TypeKind.Nullable;

    public bool IsText(int type) => KindOf(type) == TypeKind.String || (IsNullable(type) && ElementOf(type) == (int)TypeKind.String);

    public bool IsOwner(int type) =>
        KindOf(type) is TypeKind.Owner or TypeKind.Array || (IsNullable(type) && !IsCounted(ElementOf(type)));

    public bool IsSharedObject(int type) => KindOf(type) == TypeKind.Shared || (IsNullable(type) && KindOf(ElementOf(type)) == TypeKind.Shared);

    // Whether a value is one of any number of shares: a string or a shared object.
    public bool IsCounted(int type) => IsText(type) || IsSharedObject(type);

    public bool IsReference(int type) => KindOf(type) is TypeKind.SharedReference or TypeKind.ExclusiveReference;

    // Whether a value is a reference to a slice, which C# calls a span.
    public bool IsSpan(int type) => IsReference(type) && ElementOf(type) >= 0 && KindOf(ElementOf(type)) == TypeKind.Slice;

    public int Span(int element, bool isExclusive) => Reference(TypeWith(TypeKind.Slice, element), isExclusive, false);

    public bool IsLoan(int type) => IsReference(type) || KindOf(type) == TypeKind.Hold;

    public bool IsSigned(int type) => KindOf(type) is TypeKind.SByte or TypeKind.Int16 or TypeKind.Int32 or TypeKind.Int64;

    public int BitsOf(int type) => KindOf(type) switch
    {
        TypeKind.SByte or TypeKind.Byte => 8,
        TypeKind.Char or TypeKind.Int16 or TypeKind.UInt16 => 16,
        TypeKind.Int32 or TypeKind.UInt32 => 32,
        _ => 64,
    };

    // What IsMovedStruct, IsShared and IsResource need. SharedValues.cs of the compiler has the reasons.
    public void FindSharedValues()
    {
        _structsWithText.Clear();
        _structsWithOwner.Clear();
        _resources.Clear();
        foreach (var type in Classes)
        {
            if (type.IsResource)
            {
                _resources.Add(type.Id);
            }
        }

        bool hasChanged = true;
        while (hasChanged)
        {
            hasChanged = false;
            foreach (var type in Classes)
            {
                if (type.IsStruct && !_structsWithText.Contains(type.Id) && HasFieldWithText(type))
                {
                    _structsWithText.Add(type.Id);
                    hasChanged = true;
                }

                if (type.IsStruct && !_structsWithOwner.Contains(type.Id) && HasFieldWithOwner(type))
                {
                    _structsWithOwner.Add(type.Id);
                    hasChanged = true;
                }
            }
        }
    }

    private bool HasFieldWithText(ClassInfo type)
    {
        for (int i = 0; i < type.FieldCount; i++)
        {
            int field = Fields[type.FirstField + i].Type;
            if (IsCounted(field) || (KindOf(field) == TypeKind.Struct && _structsWithText.Contains(Types[field].Class)))
            {
                return true;
            }
        }

        return false;
    }

    private bool HasFieldWithOwner(ClassInfo type)
    {
        for (int i = 0; i < type.FieldCount; i++)
        {
            int field = Fields[type.FirstField + i].Type;
            if (IsOwner(field) || IsMovedStruct(field))
            {
                return true;
            }
        }

        return false;
    }

    // Whether a value is a struct with an object or array, at any depth. It moves as an object does.
    public bool IsMovedStruct(int type) => KindOf(type) == TypeKind.Struct && _structsWithOwner.Contains(Types[type].Class);

    public bool IsShared(int type) =>
        IsCounted(type) || (KindOf(type) == TypeKind.Struct && _structsWithText.Contains(Types[type].Class) && !IsMovedStruct(type));

    public bool IsReleased(int type) => IsOwner(type) || IsShared(type) || IsMovedStruct(type);

    public bool IsResource(int type)
    {
        int inner = IsNullable(type) ? ElementOf(type) : type;
        return inner >= 0 && KindOf(inner) == TypeKind.Owner && _resources.Contains(Types[inner].Class);
    }

    public bool IsCopied(int type) => (IsScalar(type) || KindOf(type) == TypeKind.Struct) && !IsReleased(type);

    public static int SuccessorCount(Block block) => block.Kind switch
    {
        TerminatorKind.Goto or TerminatorKind.Call => 1,
        TerminatorKind.CondBranch => 2,
        _ => 0,
    };

    public static int Successor(Block block, int position) => position == 0 ? block.Next : block.Otherwise;

    public static Place Whole(int local) => new Place { Root = local };

    // What a local reference refers to.
    public static Place Behind(int local) => new Place { Root = local, First = 0, Count = 1 };

    public bool IsReferent(Place place) => place.Count > 0 && Projections[place.First].Kind == ProjectionKind.Referent;

    // The object of an owner that can be null.
    public Place NonNull(Place place) => Rebase(new Place { First = 1, Count = 1 }, 0, place);

    // An object behind an interface as one of its class.
    public Place As(Place place, int type)
    {
        var seen = Rebase(new Place(), 0, place);
        Projections.Add(new Projection { Kind = ProjectionKind.As, Id = type });
        seen.Count++;
        return seen;
    }

    // The place that has the same position in another one as this has in the one of its first projections.
    public Place Rebase(Place place, int count, Place to)
    {
        int first = Projections.Count;
        for (int i = 0; i < to.Count; i++)
        {
            var projection = Projections[to.First + i];
            Projections.Add(projection);
        }

        for (int i = count; i < place.Count; i++)
        {
            var projection = Projections[place.First + i];
            Projections.Add(projection);
        }

        return new Place { Root = to.Root, First = first, Count = Projections.Count - first };
    }

    public Place WithoutNonNull(Place place)
    {
        while (place.Count > 0 && Projections[place.First + place.Count - 1].Kind is ProjectionKind.NonNull or ProjectionKind.As)
        {
            place.Count--;
        }

        return place;
    }

    // Whether the first span starts before the second one.
    public bool StartsBefore(int a, int b) => Spans[a].StartLine < Spans[b].StartLine
        || (Spans[a].StartLine == Spans[b].StartLine && Spans[a].StartColumn < Spans[b].StartColumn);

    // The one of two spans that starts first, if there is one.
    public int First(int a, int b) => a < 0 || (b >= 0 && StartsBefore(b, a)) ? b : a;

    public bool IsSameSpan(int a, int b)
    {
        if (a < 0 || b < 0)
        {
            return a == b;
        }

        var first = Spans[a];
        var second = Spans[b];
        return first.File == second.File && first.StartLine == second.StartLine && first.StartColumn == second.StartColumn
            && first.EndLine == second.EndLine && first.EndColumn == second.EndColumn;
    }

    public string Position(int span) => $"line {Spans[span].StartLine}, column {Spans[span].StartColumn}";

    // Two projections are the same whatever a NonNull says about its proof.
    private static bool IsSame(Projection a, Projection b) => a.Kind == b.Kind && a.Id == b.Id;

    public bool IsSamePlace(Place a, Place b) => a.Count == b.Count && IsWithin(a, b);

    public bool IsWithin(Place place, Place container)
    {
        if (place.Root != container.Root || place.Count < container.Count)
        {
            return false;
        }

        for (int i = 0; i < container.Count; i++)
        {
            if (!IsSame(Projections[place.First + i], Projections[container.First + i]))
            {
                return false;
            }
        }

        return true;
    }

    // Like IsWithin, but two indexes can have the same value.
    public bool MayBeWithin(Place place, Place container)
    {
        if (place.Root != container.Root || place.Count < container.Count)
        {
            return false;
        }

        for (int i = 0; i < container.Count; i++)
        {
            var a = Projections[place.First + i];
            var b = Projections[container.First + i];
            if (!IsSame(a, b) && !(a.Kind == ProjectionKind.Index && b.Kind == ProjectionKind.Index))
            {
                return false;
            }
        }

        return true;
    }
}

// The path that the spans have, and what a message calls the file.
internal struct SourceFile
{
    public int Path;
    public int Name;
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
    public bool IsDisposable;
    public bool IsShared;
    public bool IsThread;
    public bool IsInterface;
    public int FirstImplementer;
    public int ImplementerCount;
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
    public bool IsOfLibrary;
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

    // A field, the local that has an index, or a class.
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

    // For Wrap, Unwrap, Upcast and Downcast, the root is the source.
    public Place Place;
    public int FirstOperand;
    public int OperandCount;
    public int FirstPiece;
    public int PieceCount;

    // The type of a conversion, of elements, or of what a reference to nothing refers to.
    public int Type;

    // An operator, a class or a function of the system. For a range, 1 if it has a start and 2 more if it has a length. For a
    // split, the local that gets the second half. For a Borrow, the
    // interface as which it lends an object, or -1.
    public int Code;

    // IsExclusive, IsPeek, IsNew, IsWrite, IsTrusted, or IsChecked. Of a Write or WriteLineEnd: IsError.
    public bool Flag;
    public bool IsWidened;
    public bool IsLent;
}

// Of a Replace, the value is a Use. A Write has its operands in the value, and a Split its position.
internal struct Statement
{
    public StatementKind Kind;

    // What is assigned, replaced, checked, or bound to a reference.
    public Place Place;
    public Rvalue Value;

    // The local that ends, is freed, is closed, gets another place or gets the first half.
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

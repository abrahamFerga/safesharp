using System.Collections.Immutable;
using SafeSharp.Analysis;
using SafeSharp.IR;

namespace SafeSharp.IntegrationTests;

/// <summary>
/// Programs in MIR, before the analyses, whose structs have objects (ADR-0030). The frontend writes only some of them. Many are
/// wrong: they use, move or borrow what is not there any more.
/// </summary>
internal sealed class MovedStructPrograms
{
    private static readonly MirType Node = MirType.Owner(new ClassId(0));
    private static readonly MirType Slot = MirType.Struct(new ClassId(1));
    private static readonly MirType Outer = MirType.Struct(new ClassId(2));
    private static readonly MirType Label = MirType.Struct(new ClassId(3));
    private static readonly MirType Both = MirType.Struct(new ClassId(4));
    private static readonly MirType Tree = MirType.Owner(new ClassId(5));
    private static readonly MirType Branch = MirType.Struct(new ClassId(6));
    private static readonly MirType Second = MirType.Owner(new ClassId(7));
    private static readonly MirType First = MirType.Owner(new ClassId(8));
    private static readonly MirType ToSecond = MirType.Struct(new ClassId(9));
    private static readonly MirType ToBoth = MirType.Struct(new ClassId(10));
    private static readonly MirType ToFirst = MirType.Struct(new ClassId(11));
    private static readonly MirType Text = MirType.Nullable(MirType.String);

    /// <summary>
    /// A node and a tree contain themselves in fields and through structs, the tree also in arrays. The first class and the
    /// second one contain each other only through structs, one of them in another struct.
    /// </summary>
    public static readonly ImmutableArray<MirClass> Classes =
    [
        new(new ClassId(0), "Node", [new("Number", MirType.Int32), new("Next", MirType.Nullable(Node)), new("Rest", Slot)]),
        new(new ClassId(1), "Slot", [new("Value", MirType.Nullable(Node)), new("Size", MirType.Int32), new("Text", Text)], IsStruct: true),
        new(new ClassId(2), "Outer", [new("Inner", Slot), new("Items", MirType.Nullable(MirType.Int32Array))], IsStruct: true),
        new(new ClassId(3), "Label", [new("Text", Text), new("Size", MirType.Int32)], IsStruct: true),
        new(new ClassId(4), "Both", [new("Value", MirType.Nullable(Node)), new("Label", Label)], IsStruct: true),
        new(new ClassId(5), "Tree", [new("Number", MirType.Int32), new("Branch", Branch), new("Both", Both), new("Direct", MirType.Nullable(Tree))]),
        new(new ClassId(6), "Branch", [new("Left", MirType.Nullable(Tree)), new("Others", MirType.Nullable(MirType.Array(MirType.Nullable(Tree))))], IsStruct: true),
        new(new ClassId(7), "Second", [new("Text", MirType.String), new("Way", ToBoth), new("Label", Label)]),
        new(new ClassId(8), "First", [new("Way", ToSecond), new("Number", MirType.Int32)]),
        new(new ClassId(9), "ToSecond", [new("Second", MirType.Nullable(Second))], IsStruct: true),
        new(new ClassId(10), "ToBoth", [new("Inner", ToFirst), new("Other", MirType.Nullable(Node)), new("Again", ToFirst)], IsStruct: true),
        new(new ClassId(11), "ToFirst", [new("First", MirType.Nullable(First))], IsStruct: true),
    ];

    private static readonly MirType[] Values =
    [
        MirType.Int32, MirType.Bool, Text, Label, Node, MirType.Nullable(Node), Slot, Slot, Slot, Outer, Outer, Both, Both, Tree,
        MirType.Nullable(Tree), Branch, Second, MirType.Nullable(Second), First, MirType.Nullable(First), ToSecond, ToBoth, ToFirst,
    ];

    /// <summary>What the methods get and return. Their numbers are one more than the positions.</summary>
    private static readonly (MirType Returned, MirType[] Parameters)[] Signatures =
    [
        (Slot, [Slot, MirType.Nullable(Node)]),
        (MirType.Void, [MirType.Reference(Slot, isExclusive: true)]),
        (MirType.Int32, [MirType.Reference(Outer, isExclusive: false)]),
        (MirType.Nullable(Node), [MirType.Reference(Node, isExclusive: true, isLent: true), Both]),
        (Outer, [MirType.Reference(Tree, isExclusive: true, isLent: true)]),
        (ToBoth, [MirType.Reference(First, isExclusive: true), Branch]),
    ];

    private readonly Random _random;
    private readonly List<MirLocal> _locals = [];
    private List<MirStatement> _statements = [];
    private int _line;

    private MovedStructPrograms(Random random) => _random = random;

    /// <summary>A program whose structure is right.</summary>
    /// <param name="isAccepted">Whether the analyses and the verifier accept it. Otherwise nearly every program has errors, mostly in several methods.</param>
    public static MirProgram Generate(Random random, bool isAccepted)
    {
        var generator = new MovedStructPrograms(random);
        return new MirProgram(
            Classes,
            [generator.Method(0, MirType.Int32, [], isAccepted), .. Signatures.Select((s, i) => generator.Method(i + 1, s.Returned, s.Parameters, isAccepted))],
            new MethodId(0));
    }

    /// <summary>Tries again until the method is as it should be.</summary>
    private MirMethod Method(int id, MirType returned, MirType[] parameters, bool isAccepted)
    {
        while (true)
        {
            var method = Create(id, returned, parameters);
            MirMethod[] all = [.. Enumerable.Range(0, Signatures.Length + 1).Select(i => i == id ? method : Empty(i))];
            var program = new MirProgram(Classes, [.. all], new MethodId(0));
            if (MirVerifier.CheckLowered(program).IsEmpty && IsAccepted(program) is { } accepted && (accepted || !isAccepted))
            {
                return method;
            }
        }
    }

    /// <summary>
    /// Null if a diagnostic would have no place in the source. The analyses rely on the frontend for some rules, for example that
    /// nothing uses a reference that was passed on, so this also asks the verifier.
    /// </summary>
    private static bool? IsAccepted(MirProgram lowered)
    {
        try
        {
            var program = ReferenceLiveness.Run(lowered);
            var ownership = OwnershipAnalysis.Run(program);
            return ownership.Diagnostics.AddRange(BorrowAnalysis.Run(program)).AddRange(NullAnalysis.Run(program)).IsEmpty
                && MirVerifier.TryVerify(ownership.Program!, out _, out _);
        }
        catch (InvalidOperationException)
        {
            return null;
        }
    }

    private static string NameOf(int id) => $"Program.M{id}()";

    private static MirMethod Empty(int id)
    {
        var (returned, parameters) = id == 0 ? (MirType.Int32, []) : Signatures[id - 1];
        return new MirMethod(
            new MethodId(id), NameOf(id), returned, parameters.Length, [new MirLocal(LocalId.Return, returned, MirLocalKind.Return, null), .. parameters.Select(Parameter)],
            [new MirBlock([], new MirTerminator.Fail(MirFailure.InvalidArgument))]);
    }

    private static MirLocal Parameter(MirType type, int position) => new(new LocalId(position + 1), type, MirLocalKind.Parameter, $"p{position}");

    private MirMethod Create(int id, MirType returned, MirType[] parameters)
    {
        _locals.Clear();
        _locals.Add(new MirLocal(LocalId.Return, returned, MirLocalKind.Return, null));
        _locals.AddRange(parameters.Select(Parameter));
        _statements = [];
        Start(MirType.Int32); // For indexes and conditions.
        Start(MirType.Bool);
        int count = _random.Next(3, 9);
        for (int i = 0; i < count; i++)
        {
            Start(Values[_random.Next(Values.Length)]);
        }

        var blocks = new List<MirBlock>();
        int length = _random.Next(1, 6);
        for (int block = 0; block < length; block++)
        {
            for (int i = _random.Next(1, 5); i > 0; i--)
            {
                Statement();
            }

            blocks.Add(new MirBlock([.. _statements], block == length - 1 ? End(returned) : Terminator(block, length)));
            blocks[^1] = blocks[^1] with { Statements = [.. _statements] };
            _statements = [];
        }

        return new MirMethod(new MethodId(id), NameOf(id), returned, parameters.Length, [.. _locals], [.. blocks]);
    }

    private MirTerminator End(MirType returned)
    {
        if (returned != MirType.Void)
        {
            Assign(LocalId.Return, Value(returned));
        }

        // The scope of every variable ends.
        _statements.AddRange(_locals.Skip(1).Where(l => IsReleased(l.Type) || (l.Type.IsReference && l.Kind == MirLocalKind.Parameter)).Reverse().Select(l => new MirStatement.StorageDead(l.Id)));
        return new MirTerminator.Return();
    }

    private MirTerminator Terminator(int block, int length)
    {
        var next = Target();
        switch (_random.Next(4))
        {
            case 0:
                return new MirTerminator.Goto(next);
            case 1:
                int callee = _random.Next(Signatures.Length);
                var (returned, parameters) = Signatures[callee];
                MirOperand?[] arguments = [.. parameters.Select(Argument)];
                if (arguments.Contains(null))
                {
                    return new MirTerminator.Goto(next);
                }

                Place? destination = returned == MirType.Void ? null : new Place(NewLocal(returned));
                return new MirTerminator.Call(new MethodId(callee + 1), [.. arguments.OfType<MirOperand>()], destination, next, Span());
            default:
                var condition = PickLocal(MirType.Bool);
                if (_random.Next(2) == 0 && PickPlace(t => t.IsNullable) is { } tested)
                {
                    Assign(condition, new MirRvalue.IsNull(tested));
                }

                return new MirTerminator.CondBranch(new MirOperand.Copy(new Place(condition)), next, Target());
        }

        BlockId Target() => new(_random.Next(8) == 0 ? _random.Next(1, length) : _random.Next(block + 1, length));
    }

    /// <summary>Null for a reference if there is nothing that it can refer to.</summary>
    private MirOperand? Argument(MirType type) =>
        !type.IsReference ? Operand(type) : Borrowed(type) is { } reference ? new MirOperand.Move(reference) : null;

    /// <summary>A new reference to something, if there is a place for it.</summary>
    private LocalId? Borrowed(MirType type)
    {
        if (PickPlace(t => t == type.Referent) is not { } place)
        {
            return null;
        }

        var reference = NewLocal(type);
        Assign(reference, new MirRvalue.Borrow(place, type.Kind == MirTypeKind.ExclusiveReference, IsLent: type.IsLent));
        return reference;
    }

    private void Statement()
    {
        switch (_random.Next(12))
        {
            case 0 or 1 when PickPlace(t => t.IsOwner || t.Kind == MirTypeKind.Struct) is { } borrowed:
                var referent = TypeOf(borrowed);
                Borrowed(MirType.Reference(referent, _random.Next(3) > 0, referent is { IsOwner: true, IsNullable: false } && _random.Next(2) == 0));
                return;
            case 2 when PickPlace(t => t.IsNullable) is { } tested:
                _statements.Add(new MirStatement.Check(tested, Span()));
                return;
            case 3 when PickPlace(t => t == Label || t == Text) is { } shared:
                Assign(NewLocal(TypeOf(shared)), new MirRvalue.Share(shared));
                return;
            case 4 when PickPlace(t => t == MirType.Int32) is { } read:
                Assign(NewLocal(MirType.Int32), new MirRvalue.Use(new MirOperand.Copy(read)));
                return;
            case 5 when _random.Next(3) == 0 && PickPlace(t => t.IsOwner) is { } held:
                var hold = NewLocal(MirType.Hold);
                Assign(hold, new MirRvalue.Hold(held.WithoutNonNull()));
                Statement();
                _statements.Add(new MirStatement.StorageDead(hold));
                return;
            case 6 or 7 when PickPlace(CanBeTaken) is { IsLocal: false } taken:
                Assign(NewLocal(TypeOf(taken)), new MirRvalue.Take(taken));
                return;
            case 8 when _random.Next(4) == 0 && Locals(Slot) is { Length: > 0 } ended:
                _statements.Add(new MirStatement.StorageDead(ended[_random.Next(ended.Length)])); // As at the end of a block.
                return;
            default:
                if (PickPlace(_ => true) is not { } place)
                {
                    return;
                }

                var type = TypeOf(place);
                if (place.IsLocal)
                {
                    Assign(place.Root, Value(type));
                }
                else if (IsReleased(type))
                {
                    var value = Operand(type);
                    _statements.Add(new MirStatement.Replace(place, value, Span()));
                }
                else
                {
                    _statements.Add(new MirStatement.Assign(place, new MirRvalue.Use(Operand(type)), Span()));
                }

                return;
        }
    }

    /// <summary>A local that has a value from the start, except for a few.</summary>
    private void Start(MirType type)
    {
        var local = new LocalId(_locals.Count);
        var value = type.IsNullable || (type.Kind == MirTypeKind.Struct && _random.Next(4) == 0) ? new MirRvalue.Use(MirOperand.DefaultOf(type)) : Value(type);
        _locals.Add(new MirLocal(local, type, MirLocalKind.User, $"v{local.Index}"));
        if (_random.Next(30) > 0)
        {
            Assign(local, value);
        }
    }

    private MirRvalue Value(MirType type)
    {
        if (type.Kind == MirTypeKind.Nullable && _random.Next(2) == 0 && Locals(type.Element!) is { Length: > 0 } sources)
        {
            return new MirRvalue.Wrap(sources[_random.Next(sources.Length)]);
        }

        if (type.Kind == MirTypeKind.Owner && _random.Next(6) == 0 && Locals(MirType.Nullable(type)) is { Length: > 0 } maybe)
        {
            var source = maybe[_random.Next(maybe.Length)];
            _statements.Add(new MirStatement.Check(new Place(source), Span()));
            return new MirRvalue.Unwrap(source);
        }

        if (CanBeTaken(type) && _random.Next(3) == 0 && PickPlace(t => t == type) is { IsLocal: false } place)
        {
            return new MirRvalue.Take(place);
        }

        return type.Kind == MirTypeKind.Owner || (type.Kind == MirTypeKind.Struct && _random.Next(2) == 0)
            ? new MirRvalue.Construct(type.Class, [.. Classes[type.Class.Index].Fields.Select(f => Operand(f.Type))])
            : new MirRvalue.Use(Operand(type));
    }

    private MirOperand Operand(MirType type)
    {
        if (IsReleased(type) && _random.Next(2) == 0 && Locals(type) is { Length: > 0 } sources)
        {
            return new MirOperand.Move(sources[_random.Next(sources.Length)]);
        }

        if (type.Kind == MirTypeKind.Owner)
        {
            var created = NewLocal(type);
            Assign(created, new MirRvalue.Construct(type.Class, [.. Classes[type.Class.Index].Fields.Select(f => Operand(f.Type))]));
            return new MirOperand.Move(created);
        }

        if (type.Kind == MirTypeKind.Array)
        {
            var created = NewLocal(type);
            Assign(created, new MirRvalue.AllocateArray(type.Element!, MirOperand.ConstInt32(2)));
            return new MirOperand.Move(created);
        }

        return type == MirType.String ? new MirOperand.ConstString("text") : type == MirType.Int32 ? MirOperand.ConstInt32(_random.Next(9)) : MirOperand.DefaultOf(type);
    }

    private static bool CanBeTaken(MirType type) => (type.IsNullable && !type.IsText) || IsMoved(type);

    private static bool IsMoved(MirType type) => type.Kind == MirTypeKind.Struct && type != Label;

    private static bool IsReleased(MirType type) => type.IsReleased || type.Kind == MirTypeKind.Struct;

    private void Assign(LocalId local, MirRvalue value) => _statements.Add(new MirStatement.Assign(new Place(local), value, Span()));

    /// <summary>Every statement has a line of its own.</summary>
    private SourceSpan Span() => new("Moved.cs", ++_line, 1 + (_line % 7), _line, 20);

    private LocalId NewLocal(MirType type)
    {
        var local = new LocalId(_locals.Count);
        bool isVariable = type != MirType.Hold && _random.Next(3) > 0;
        _locals.Add(new MirLocal(local, type, isVariable ? MirLocalKind.User : MirLocalKind.Temporary, isVariable ? $"v{local.Index}" : null));
        return local;
    }

    private LocalId[] Locals(MirType type) => [.. _locals.Skip(1).Where(l => l.Type == type).Select(l => l.Id)];

    private LocalId PickLocal(MirType type)
    {
        var locals = Locals(type);
        return locals[_random.Next(locals.Length)];
    }

    /// <summary>A random place of a type, in any local or behind any reference.</summary>
    private Place? PickPlace(Func<MirType, bool> isWanted)
    {
        for (int attempt = 0; attempt < 40; attempt++)
        {
            var root = _locals[_random.Next(1, _locals.Count + 1) % _locals.Count];
            if (root.Type == MirType.Hold || root.Id == LocalId.Return)
            {
                continue;
            }

            var place = new Place(root.Id);
            var type = root.Type;
            if (type.IsReference)
            {
                (place, type) = (place.Referent(), type.Referent);
            }

            for (int step = 0; step < 7 && !(isWanted(type) && _random.Next(2) == 0); step++)
            {
                if (type.IsNullable && !type.IsText)
                {
                    (place, type) = (place.NonNull(isAsserted: true), type.Element!);
                }
                else if (type.Kind is MirTypeKind.Owner or MirTypeKind.Struct)
                {
                    var fields = Classes[type.Class.Index].Fields;
                    int field = _random.Next(fields.Length);
                    (place, type) = (place.Field(new FieldId(field)), fields[field].Type);
                }
                else if (type.Kind == MirTypeKind.Array)
                {
                    (place, type) = (place.Element(PickLocal(MirType.Int32)), type.Element!);
                }
                else
                {
                    break;
                }
            }

            if (isWanted(type))
            {
                return place;
            }
        }

        return null;
    }

    private MirType TypeOf(Place place) => place.Path.Aggregate(_locals[place.Root.Index].Type, (type, step) => step is MirProjection.Field { Id: var id }
        ? Classes[type.Class.Index].Fields[id.Index].Type
        : type.Element!);
}

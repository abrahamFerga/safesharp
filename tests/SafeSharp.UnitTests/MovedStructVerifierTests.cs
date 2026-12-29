using System.Collections.Immutable;
using System.Globalization;
using SafeSharp.IR;

namespace SafeSharp.UnitTests;

/// <summary>Hand-built MIR for structs with objects, which move as an object does (ADR-0030, section 7).</summary>
public class MovedStructVerifierTests
{
    private static readonly ClassId NodeId = new(0);
    private static readonly ClassId SlotId = new(1);
    private static readonly ClassId OuterId = new(2);
    private static readonly ClassId HandleId = new(3);

    private static readonly MirType Node = MirType.Owner(NodeId);
    private static readonly MirType Maybe = MirType.Nullable(Node);
    private static readonly MirType Slot = MirType.Struct(SlotId);
    private static readonly MirType Outer = MirType.Struct(OuterId);
    private static readonly MirType Text = MirType.Nullable(MirType.String);
    private static readonly MirType Items = MirType.Nullable(MirType.Int32Array);
    private static readonly MirType RefSlot = MirType.Reference(Slot, isExclusive: true);
    private static readonly MirType InSlot = MirType.Reference(Slot, isExclusive: false);
    private static readonly MirType RefMaybe = MirType.Reference(Maybe, isExclusive: true);
    private static readonly MirType LentNode = MirType.Reference(Node, isExclusive: true, isLent: true);

    /// <summary>A node contains itself, also through a struct.</summary>
    private static readonly ImmutableArray<MirClass> Classes =
    [
        new(NodeId, "Node", [new MirField("Number", MirType.Int32), new MirField("Next", Maybe), new MirField("Rest", Slot)]),
        new(SlotId, "Slot", [new MirField("Value", Maybe), new MirField("Size", MirType.Int32), new MirField("Text", Text)], IsStruct: true),
        new(OuterId, "Outer", [new MirField("Inner", Slot), new MirField("Items", Items)], IsStruct: true),
        new(HandleId, "Handle", [new MirField("Number", MirType.Int64)], IsResource: true),
    ];

    private static readonly MirOperand One = MirOperand.ConstInt32(1);
    private static readonly MirOperand Nothing = new MirOperand.ConstNull(Maybe);
    private static readonly MirOperand NoText = new MirOperand.ConstNull(Text);
    private static readonly MirOperand ZeroSlot = new MirOperand.ConstZero(Slot);
    private static readonly MirStatement Result = Set(At(0), MirOperand.ConstInt32(0));

    [Fact]
    public void Fields_of_structs_can_be_owners_with_null_and_moved_structs()
    {
        CheckField(null, Maybe);
        CheckField(null, Items);
        CheckField(null, MirType.Nullable(MirType.Array(Maybe)));
        CheckField(null, Slot);
        CheckField(null, Outer);

        CheckField("S: field F has invalid type Owner(0)", Node);
        CheckField("S: field F has invalid type Array(Int32)", MirType.Int32Array);
        CheckField("S: field F has invalid type Nullable(Struct(1))", MirType.Nullable(Slot));
        CheckField("S: field F has invalid type Nullable(Owner(9))", MirType.Nullable(MirType.Owner(new ClassId(9))));
        CheckField("S: field F has invalid type Owner(3)", MirType.Owner(HandleId));
        CheckField("S: field F is a resource", MirType.Nullable(MirType.Owner(HandleId)));
        CheckField("S: field F has invalid type ExclusiveReference(Struct(1))", RefSlot);

        // A class can have the same fields.
        Expect(null, Program([.. Classes, new MirClass(new ClassId(4), "C", [new MirField("F", Outer)])], [], new MirBlock([Result], new MirTerminator.Return())));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Fields_of_structs_are_no_type_parameters(bool isNullable)
    {
        var parameter = MirType.Owner(new ClassId(4));
        var type = isNullable ? MirType.Nullable(parameter) : parameter;
        var errors = MirVerifier.CheckLowered(Program(
            [.. Classes, new MirClass(new ClassId(4), "T of S", [], TypeParameter: "T"), new MirClass(new ClassId(5), "S", [new MirField("F", type)], IsStruct: true)],
            [],
            new MirBlock([Result], new MirTerminator.Return())));
        Assert.StartsWith("S: field F has invalid type", Assert.Single(errors), StringComparison.Ordinal);
    }

    [Fact]
    public void A_struct_can_contain_itself_only_through_an_owner()
    {
        // The third way, through a class that has the struct as a field, is what Node and Slot do.
        CheckField(null, MirType.Nullable(MirType.Owner(new ClassId(5))), new MirClass(new ClassId(5), "C", [new MirField("S", MirType.Struct(new ClassId(4)))]));
        CheckField("S: struct contains itself", MirType.Struct(new ClassId(4)));
        CheckField(
            "S: struct contains itself",
            MirType.Struct(new ClassId(5)),
            new MirClass(new ClassId(5), "R", [new MirField("Value", Maybe), new MirField("S", MirType.Struct(new ClassId(4)))], IsStruct: true));
    }

    [Fact]
    public void Arrays_have_no_moved_structs()
    {
        foreach (var type in new[] { Slot, Outer })
        {
            Check($"has invalid type Array({type})", [MirType.Array(type)], Result);
            Check($"has invalid type Nullable(Array({type}))", [MirType.Nullable(MirType.Array(type))], Result);
            Check($"has invalid type ExclusiveReference(Array({type}))", [MirType.Reference(MirType.Array(type), true)], Result);
            Check($"allocates an array of {type}", [MirType.Int32Array], Assign(1, new MirRvalue.AllocateArray(type, One)), Drop(1), Result);
            Check($"creates an array of {type}", [MirType.Int32Array], Assign(1, new MirRvalue.NewArray(type, [new MirOperand.ConstZero(type)])), Drop(1), Result);
        }

        // Also not in the array of a collection.
        var list = new MirClass(new ClassId(4), "List", [new MirField("items", MirType.Array(Slot)), new MirField("count", MirType.Int32)]);
        Expect("List: field items has invalid type Array(Struct(1))", Program([.. Classes, list], [], new MirBlock([Result], new MirTerminator.Return())));
        CheckField("S: field F has invalid type Nullable(Array(Struct(1)))", MirType.Nullable(MirType.Array(Slot)));

        // Objects that can be null stay possible.
        Check(null, [MirType.Array(Maybe)], Assign(1, new MirRvalue.AllocateArray(Maybe, One)), Drop(1), Result);
    }

    [Fact]
    public void Locks_and_resources_have_no_moved_structs()
    {
        Holder("L: a lock with a struct that moves", new MirClass(new ClassId(4), "L", [new MirField("Value", Slot)], IsLock: true));
        Holder(null, new MirClass(new ClassId(4), "L", [new MirField("Value", Node)], IsLock: true));
        Holder("R: field Extra is a struct that moves", new MirClass(new ClassId(4), "R", [new MirField("Handle", MirType.Int64), new MirField("Extra", Slot)], IsResource: true));
        Holder(null, new MirClass(new ClassId(4), "R", [new MirField("Handle", MirType.Int64), new MirField("Extra", MirType.Int32)], IsResource: true));

        static void Holder(string? error, MirClass type) => Expect(error, Program([.. Classes, type], [], new MirBlock([Result], new MirTerminator.Return())));
    }

    [Fact]
    public void Threads_get_no_moved_structs()
    {
        const string Error = "its signature does not fit";
        static MirType In(MirType type) => MirType.Reference(type, isExclusive: false);
        static MirType Ref(MirType type) => MirType.Reference(type, isExclusive: true);
        var plain = MirType.Struct(new ClassId(5));
        var @lock = MirType.Owner(new ClassId(4));

        Parallel(null, plain, MirType.Int32);
        Parallel(null, Node, MirType.Int32);
        Parallel(Error, Slot, MirType.Int32);
        Parallel(Error, plain, Slot);
        Locked(null, plain);
        Locked(Error, Slot);

        void Parallel(string? error, MirType work, MirType shared) =>
            Trusted(error, new MirParallelCall(new MethodId(1)), [MirType.Int32, In(work), In(shared)], [In(work), MirType.Int32, In(shared)]);

        void Locked(string? error, MirType change) =>
            Trusted(error, new MirLockedCall(new MethodId(1)), [In(@lock), Ref(change)], [Ref(change), Ref(MirType.Int32)]);

        void Trusted(string? error, MirTrustedBody body, MirType[] own, MirType[] target) => Expect(error, Program(
            [
                .. Classes,
                new MirClass(new ClassId(4), "L", [new MirField("Value", MirType.Int32)], IsLock: true),
                new MirClass(new ClassId(5), "Plain", [new MirField("X", MirType.Int32)], IsStruct: true),
            ],
            [],
            [new MirBlock([Result], new MirTerminator.Return())],
            Method(1, MirType.Void, target, [], Block([.. target.Select((type, i) => (type, i)).Where(p => p.type.IsReference).Select(p => End(p.i + 1))])),
            Method(2, MirType.Void, own, [], new MirBlock([], new MirTerminator.Fail(MirFailure.InvalidArgument))) with { Trusted = body, IsOfLibrary = true }));
    }

    [Fact]
    public void Locals_are_moved_and_dropped_exactly_once()
    {
        MirType[] types = [Slot, Slot, Outer, Maybe, MirType.Int32];
        Check(null, types, Set(1, ZeroSlot), Drop(1), Result);
        Check(null, types, [.. NewSlot(1, 4), Set(2, Move(1)), Drop(2), Result]);
        Check(null, types, [.. NewSlot(1, 4), Assign(3, new MirRvalue.Construct(OuterId, [Move(1), new MirOperand.ConstNull(Items)])), Drop(3), Result]);
        Check(null, types, Set(1, ZeroSlot), Drop(1), Set(1, ZeroSlot), Drop(1), Result); // The variable can be used again.

        Check("copies _1 of type Struct(1)", types, Set(1, ZeroSlot), Set(2, Copy(At(1))), Drop(1), Drop(2), Result);
        Check("shares _1 of type Struct(1)", types, Set(1, ZeroSlot), Assign(2, new MirRvalue.Share(At(1))), Drop(1), Drop(2), Result);
        Check("copies _3.0 of type Struct(1)", types, Set(3, new MirOperand.ConstZero(Outer)), Set(2, Copy(At(3, 0))), Drop(2), Drop(3), Result);
        Check("shares _3.0 of type Struct(1)", types, Set(3, new MirOperand.ConstZero(Outer)), Assign(2, new MirRvalue.Share(At(3, 0))), Drop(2), Drop(3), Result);
        Check("copies _3 of type Struct(2)", types, Set(3, new MirOperand.ConstZero(Outer)), Assign(3, new MirRvalue.Use(Copy(At(3)))), Drop(3), Result);

        Check("move from _1, which is not live", types, Set(1, ZeroSlot), Set(2, Move(1)), Drop(2), Set(2, Move(1)), Drop(2), Result);
        Check("drop of _1, which is not live", types, Set(1, ZeroSlot), Drop(1), Drop(1), Result);
        Check("drop of _1, which is not live", types, Set(1, ZeroSlot), Set(2, Move(1)), Drop(1), Drop(2), Result);
        Check("drop of _1, which is not live", types, Drop(1), Result);
        Check("returns without ending [_1]", types, Set(1, ZeroSlot), Result);
        Check("returns without ending [_2]", types, Set(1, ZeroSlot), Set(2, Move(1)), Result);
        Check("assignment to live owner _1", types, Set(1, ZeroSlot), Set(1, ZeroSlot), Drop(1), Result);
        Check("replaces _1 of type Struct(1)", types, Set(1, ZeroSlot), new MirStatement.Replace(At(1), ZeroSlot), Drop(1), Result);
        Check("_1 is not a reference", types, Set(1, ZeroSlot), End(1), Result);
        Check("_1 is not a resource", types, Set(1, ZeroSlot), new MirStatement.Close(new LocalId(1)), Result);
        Check("writes a value of type Struct(1)", types, Set(1, ZeroSlot), new MirStatement.Write(Move(1)), Result);
        Check(
            "Equal of Struct(1)",
            [Slot, Slot, MirType.Bool],
            Set(1, ZeroSlot), Set(2, ZeroSlot), Assign(3, new MirRvalue.Binary(MirBinaryOperator.Equal, Move(1), Move(2))), Result);
        Check(
            "move from _1, which is not live",
            [Slot, Outer, MirType.Struct(new ClassId(4))],
            [new MirClass(new ClassId(4), "Two", [new MirField("A", Slot), new MirField("B", Slot)], IsStruct: true)],
            Set(1, ZeroSlot), Assign(3, new MirRvalue.Construct(new ClassId(4), [Move(1), Move(1)])), Drop(3), Result);
    }

    [Fact]
    public void Parts_of_a_moved_struct_are_ordinary_places()
    {
        MirType[] types = [Slot, MirType.Int32, Text, MirType.Bool, MirType.Hold, RefMaybe, MirType.Reference(Node, false, isLent: true), Maybe];
        MirStatement[] start = NewSlot(1, 8);
        Part(null, Set(2, Copy(At(1, 1))));
        Part(null, Set(At(1, 1), One));
        Part(null, Assign(3, new MirRvalue.Share(At(1, 2))), Drop(3));
        Part(null, new MirStatement.Replace(At(1, 2), NoText));
        Part(null, Assign(4, new MirRvalue.IsNull(At(1, 0))));
        Part(null, new MirStatement.Check(At(1, 0).NonNull()));
        Part(null, Assign(5, new MirRvalue.Hold(At(1, 0))), Set(NumberOf(At(1, 0)), One), End(5));
        Part(null, Borrow(6, At(1, 0), isExclusive: true), new MirStatement.Replace(At(6).Referent(), Nothing), End(6));
        Part(null, Assign(7, new MirRvalue.Borrow(At(1, 0).NonNull(), false, IsLent: true)), Set(2, Copy(At(7).Referent().Field(new FieldId(0)))), End(7));

        Part("copies _1.0 of type Nullable(Owner(0))", Set(8, Copy(At(1, 0))), Drop(8));
        Part("shares _1.0 of type Nullable(Owner(0))", Assign(8, new MirRvalue.Share(At(1, 0))), Drop(8));
        Part("holds _1 of type Struct(1)", Assign(5, new MirRvalue.Hold(At(1))), End(5));
        Part("compares _1 of type Struct(1) with null", Assign(4, new MirRvalue.IsNull(At(1))));
        Part("_1 is not an owner with an object", Assign(8, new MirRvalue.Wrap(new LocalId(1))));
        Part("_1 is not an owner or a string that can be null", Assign(8, new MirRvalue.Unwrap(new LocalId(1))));
        Part("_1 cannot be borrowed", Assign(6, new MirRvalue.Borrow(At(1), IsExclusive: true, IsLent: true)), End(6));
        Part("_1 cannot be borrowed", Assign(6, new MirRvalue.Borrow(At(1), IsExclusive: false, IsWidened: true)), End(6));

        // Nothing of it exists before or after the struct.
        foreach (MirStatement use in new[]
        {
            Set(2, Copy(At(1, 1))), Set(At(1, 1), One), Assign(4, new MirRvalue.IsNull(At(1, 0))), Assign(3, new MirRvalue.Share(At(1, 2))),
            new MirStatement.Check(At(1, 0)), Borrow(6, At(1, 0), true), Assign(5, new MirRvalue.Hold(At(1, 0))), new MirStatement.Replace(At(1, 0), Nothing),
        })
        {
            Check("_1, which is not live", types, use, Result);
            Check("_1, which is not live", types, Set(1, ZeroSlot), Drop(1), use, Result);
        }

        void Part(string? error, params MirStatement[] statements) => Check(error, types, [.. start, .. statements, Drop(1), Result]);
    }

    [Fact]
    public void A_struct_with_strings_in_a_moved_struct_can_be_shared()
    {
        var label = MirType.Struct(new ClassId(4));
        var both = MirType.Struct(new ClassId(5));
        MirClass[] more =
        [
            new(new ClassId(4), "Label", [new MirField("Text", Text), new MirField("Size", MirType.Int32)], IsStruct: true),
            new(new ClassId(5), "Both", [new MirField("Value", Maybe), new MirField("Label", label)], IsStruct: true),
        ];
        MirType[] types = [both, both, label, MirType.Reference(both, isExclusive: false), MirType.Reference(both, isExclusive: true)];
        var part = At(1, 1);
        With(null, Share(3, part), Drop(3), Drop(1));
        With(null, Share(3, part), Drop(1), Drop(3)); // The share does not need the struct any more.
        With(null, Share(3, part), new MirStatement.Replace(part, Move(3)), Drop(1));
        With(null, Borrow(4, At(1), false), Share(3, At(4).Referent().Field(new FieldId(1))), End(4), Drop(3), Drop(1));

        With("shares _1 of type Struct(5)", Share(2, At(1)), Drop(2), Drop(1));
        With("shares *_4 of type Struct(5)", Borrow(4, At(1), false), Share(2, At(4).Referent()), End(4), Drop(2), Drop(1));
        With("copies _1.1 of type Struct(4)", Set(3, Copy(part)), Drop(3), Drop(1));
        With("takes _1.1 of type Struct(4)", Take(3, part), Drop(3), Drop(1));
        With("overwrites _1.1 of type Struct(4)", Set(part, new MirOperand.ConstZero(label)), Drop(1));
        With("returns without ending [_3]", Share(3, part), Drop(1));
        With("share of _1, which is not live", Drop(1), Share(3, part), Drop(3));
        With("share of _1.1 during an exclusive loan of _1", Borrow(5, At(1), true), Share(3, part), End(5), Drop(3), Drop(1));

        static MirStatement Share(int local, Place place) => Assign(local, new MirRvalue.Share(place));

        void With(string? error, params MirStatement[] statements) => Check(error, types, more, [Set(1, new MirOperand.ConstZero(both)), .. statements, Result]);
    }

    [Fact]
    public void Take_leaves_the_rest_of_a_local_struct()
    {
        MirType[] types = [Slot, Maybe, Outer, Slot, Items, Text, Node];
        MirStatement[] outer = [.. NewSlot(4, 2), Assign(3, new MirRvalue.Construct(OuterId, [Move(4), new MirOperand.ConstNull(Items)]))];
        MirStatement[] slot = NewSlot(1, 2);
        Check(null, types, [.. slot, Take(2, At(1, 0)), Drop(2), Drop(1), Result]);
        Check(null, types, [.. slot, Take(2, At(1, 0)), Drop(1), Drop(2), Result]);
        Check(null, types, [.. slot, Take(2, At(1, 0)), Drop(2), Take(2, At(1, 0)), Drop(2), Drop(1), Result]); // The second one takes null.
        Check(null, types, [.. outer, Take(4, At(3, 0)), Take(5, At(3, 1)), Drop(5), Drop(4), Drop(3), Result]);
        Check(null, types, [.. outer, Take(2, At(3, 0, 0)), Drop(2), Drop(3), Result]);

        // Out of an object as well, also one inside the struct.
        var rest = At(3, 0, 0).NonNull().Field(new FieldId(2));
        Check(null, types, [.. outer, Take(4, rest), Drop(4), Drop(3), Result]);

        Check("returns without ending [_1]", types, [.. slot, Take(2, At(1, 0)), Drop(2), Result]);
        Check("returns without ending [_2]", types, [.. slot, Take(2, At(1, 0)), Drop(1), Result]);
        Check("returns without ending [_4]", types, [.. outer, Take(4, At(3, 0)), Drop(3), Result]);
        Check("move from _1, which is not live", types, [.. slot, Drop(1), Take(2, At(1, 0)), Drop(2), Result]);
        Check("move from _3, which is not live", types, Take(4, At(3, 0)), Drop(4), Result);
        Check("assignment to live owner _2", types, [.. slot, Take(2, At(1, 0)), Take(2, At(1, 0)), Drop(2), Drop(1), Result]);
        Check("assignment to live owner _1", types, [.. slot, Assign(1, new MirRvalue.Take(At(1, 0).NonNull().Field(new FieldId(2)))), Drop(1), Result]);
        Check("takes _1 of type Struct(1)", types, [.. slot, Take(4, At(1)), Drop(4), Drop(1), Result]);
        Check("takes _1.0! of type Owner(0)", types, [.. slot, Take(7, At(1, 0).NonNull()), Drop(7), Drop(1), Result]);
        Check("takes _1.1 of type Int32", [Slot, Maybe, MirType.Int32], [.. slot, Take(3, At(1, 1)), Drop(1), Result]);
        Check("takes _1.2 of type Nullable(String)", types, [.. slot, Take(6, At(1, 2)), Drop(6), Drop(1), Result]);
        Check("overwrites _3.0 of type Struct(1)", types, [.. slot, Set(3, new MirOperand.ConstZero(Outer)), Assign(At(3, 0), new MirRvalue.Take(rest)), Drop(3), Drop(1), Result]);
    }

    [Fact]
    public void Replace_stores_into_a_place_and_assign_into_a_local()
    {
        MirType[] types = [Outer, Slot, Maybe, Node, RefSlot];
        MirStatement[] start = [Set(1, new MirOperand.ConstZero(Outer)), .. NewSlot(2, 3)];
        MirStatement[] node = NewNode(4);
        var rest = At(4, 2);
        Check(null, types, [.. start, new MirStatement.Replace(At(1, 0), Move(2)), Drop(1), Result]);
        Check(null, types, [.. start, new MirStatement.Replace(At(1, 0), ZeroSlot), Drop(2), Drop(1), Result]);
        Check(null, types, [.. start, .. node, new MirStatement.Replace(rest, Move(2)), Drop(4), Drop(1), Result]);
        Check(null, types, [.. start, Borrow(5, At(1, 0), true), new MirStatement.Replace(At(5).Referent(), Move(2)), End(5), Drop(1), Result]);

        Check("overwrites _1.0 of type Struct(1)", types, [.. start, Set(At(1, 0), Move(2)), Drop(1), Result]);
        Check("overwrites _1.0 of type Struct(1)", types, [.. start, Set(At(1, 0), ZeroSlot), Drop(1), Drop(2), Result]);
        Check("overwrites _1.0.0 of type Nullable(Owner(0))", types, [.. start, Set(At(1, 0, 0), Nothing), Drop(1), Drop(2), Result]);
        Check("overwrites _4.2 of type Struct(1)", types, [.. start, .. node, Set(rest, Move(2)), Drop(4), Drop(1), Result]);
        Check("overwrites *_5 of type Struct(1)", types, [.. start, Borrow(5, At(1, 0), true), Set(At(5).Referent(), Move(2)), End(5), Drop(1), Result]);
        Check("replaces _1.0.1 of type Int32", types, [.. start, new MirStatement.Replace(At(1, 0, 1), One), Drop(1), Drop(2), Result]);
        Check("copies _2 of type Struct(1)", types, [.. start, new MirStatement.Replace(At(1, 0), Copy(At(2))), Drop(1), Drop(2), Result]);
        Check("write to _1, which is not live", types, [.. NewSlot(2, 3), new MirStatement.Replace(At(1, 0), Move(2)), Result]);
        Check("move from _2, which is not live", types, [.. start, new MirStatement.Replace(At(1, 0), Move(2)), new MirStatement.Replace(At(1, 0), Move(2)), Drop(1), Result]);
        Check("returns without ending [_2]", types, [.. start, new MirStatement.Replace(At(1, 0), ZeroSlot), Drop(1), Result]);
    }

    [Fact]
    public void References_give_a_moved_struct_only_if_they_are_exclusive()
    {
        MirType[] types = [Node, Slot, Maybe, RefSlot, InSlot, LentNode, MirType.Reference(Maybe, true, isLent: true), RefMaybe];
        MirStatement[] start = NewNode(1);
        var rest = At(1, 2);
        Check(null, types, [.. start, Borrow(4, rest, true), Take(2, At(4).Referent()), End(4), Drop(2), Drop(1), Result]);
        Check(null, types, [.. start, Borrow(4, rest, true), Take(3, At(4).Referent().Field(new FieldId(0))), End(4), Drop(3), Drop(1), Result]);
        Check(null, types, [.. start, Lend(6, At(1)), Take(2, At(6).Referent().Field(new FieldId(2))), End(6), Drop(2), Drop(1), Result]); // A part of a lent object.

        Check("takes *_5 of type Struct(1)", types, [.. start, Borrow(5, rest, false), Take(2, At(5).Referent()), End(5), Drop(2), Drop(1), Result]);
        Check("takes *_5.0 of type Nullable(Owner(0))", types, [.. start, Borrow(5, rest, false), Take(3, At(5).Referent().Field(new FieldId(0))), End(5), Drop(3), Drop(1), Result]);
        Check("writes to *_5, which is read-only", types, [.. start, Borrow(5, rest, false), new MirStatement.Replace(At(5).Referent(), ZeroSlot), End(5), Drop(1), Result]);
        Check("copies *_5 of type Struct(1)", types, [.. start, Borrow(5, rest, false), Set(2, Copy(At(5).Referent())), End(5), Drop(2), Drop(1), Result]);
        Check("*_5 cannot be borrowed", types, [.. start, Borrow(5, rest, false), Borrow(4, At(5).Referent(), true), End(4), End(5), Drop(1), Result]);
        Check(
            "takes *_7 of type Nullable(Owner(0))",
            types,
            Set(2, ZeroSlot), Lend(7, At(2, 0)), Take(3, At(7).Referent()), End(7), Drop(3), Drop(2), Result);
        Check(
            "writes to *_7, which is a lent object",
            types,
            Set(2, ZeroSlot), Lend(7, At(2, 0)), new MirStatement.Replace(At(7).Referent(), Nothing), End(7), Drop(2), Result);
        Check("_4 is not an owner or a string", types, [.. start, Borrow(4, rest, true), Set(2, Move(4)), Drop(2), Drop(1), Result]);

        // A reference can move on through a struct to the next one.
        var next = At(4).Referent().Field(new FieldId(0)).NonNull().Field(new FieldId(2));
        Check(null, types, [.. start, Borrow(4, rest, true), new MirStatement.Rebind(new LocalId(4), next), Take(2, At(4).Referent()), End(4), Drop(2), Drop(1), Result]);
        Check("move from _1.2 during a loan of _1.2", types, [.. start, Borrow(4, rest, true), new MirStatement.Rebind(new LocalId(4), next), Take(2, rest), End(4), Drop(2), Drop(1), Result]);
    }

    [Fact]
    public void Nothing_leaves_a_gap_in_an_array()
    {
        MirType[] types = [MirType.Array(Maybe), MirType.Int32, Slot, Maybe, RefMaybe, Slot];
        MirStatement[] start = [Assign(1, new MirRvalue.AllocateArray(Maybe, One)), Set(2, MirOperand.ConstInt32(0))];
        var rest = At(1).Element(new LocalId(2)).NonNull().Field(new FieldId(2));
        Check("takes _1[_2]!.2 of type Struct(1)", types, [.. start, Take(3, rest), Drop(3), Drop(1), Result]);
        Check("takes _1[_2]!.2.0 of type Nullable(Owner(0))", types, [.. start, Take(4, rest.Field(new FieldId(0))), Drop(4), Drop(1), Result]);
        Check(null, types, [.. start, new MirStatement.Replace(rest, ZeroSlot), Drop(1), Result]);
    }

    [Fact]
    public void A_loan_or_hold_of_a_part_keeps_the_whole_in_its_place()
    {
        MirType[] types = [Outer, Outer, Slot, Maybe, RefMaybe, MirType.Reference(Maybe, false), MirType.Hold, Slot, RefSlot];
        MirStatement[] start = [.. NewSlot(3, 4), Assign(1, new MirRvalue.Construct(OuterId, [Move(3), new MirOperand.ConstNull(Items)]))];
        var value = At(1, 0, 0);
        (MirStatement Bind, int Local, string Name)[] loans =
        [
            (Borrow(5, value, true), 5, "a loan of _1.0.0"),
            (Borrow(6, value, false), 6, "a loan of _1.0.0"),
            (Assign(7, new MirRvalue.Hold(value)), 7, "a hold of _1.0.0"),
        ];
        foreach (var (bind, local, name) in loans)
        {
            MirStatement[] bound = [.. start, bind];
            Check($"move from _1 during {name}", types, [.. bound, Set(2, Move(1)), End(local), Drop(2), Result]);
            Check($"drop of _1 during {name}", types, [.. bound, Drop(1), End(local), Result]);
            Check($"move from _1.0 during {name}", types, [.. bound, Take(8, At(1, 0)), End(local), Drop(8), Drop(1), Result]);
            Check($"move from _1.0.0 during {name}", types, [.. bound, Take(4, value), End(local), Drop(4), Drop(1), Result]);
            Check($"write to _1.0 during {name}", types, [.. bound, new MirStatement.Replace(At(1, 0), ZeroSlot), End(local), Drop(1), Result]);
            Check($"write to _1.0.0 during {name}", types, [.. bound, new MirStatement.Replace(value, Nothing), End(local), Drop(1), Result]);
            Check(local == 7 ? "exclusive borrow of _1.0 during a hold" : "loan of _1.0 conflicts", types, [.. bound, Borrow(9, At(1, 0), true), End(9), End(local), Drop(1), Result]);
            Check("returns without ending [_1", types, [.. bound, Result]);

            // Other parts are free.
            Check(null, types, [.. bound, new MirStatement.Replace(At(1, 1), new MirOperand.ConstNull(Items)), Set(At(1, 0, 1), One), End(local), Drop(1), Result]);

            // And everything is once the loan has ended.
            Check(null, types, [.. bound, End(local), Take(8, At(1, 0)), Drop(8), Drop(1), Result]);
        }

        Check("read of _1.0.1 during an exclusive loan of _1.0", [Outer, MirType.Int32, RefSlot], Set(1, new MirOperand.ConstZero(Outer)), Borrow(3, At(1, 0), true), Set(2, Copy(At(1, 0, 1))), End(3), Drop(1), Result);

        // A change of the whole struct moves the object that a hold keeps, also through a reference.
        MirStatement[] behind = [.. start, Borrow(9, At(1, 0), true), Assign(7, new MirRvalue.Hold(At(9).Referent().Field(new FieldId(0))))];
        Check("move from *_9 during a hold of *_9.0", types, [.. behind, Take(8, At(9).Referent()), End(7), End(9), Drop(8), Drop(1), Result]);
        Check("write to *_9 during a hold of *_9.0", types, [.. behind, new MirStatement.Replace(At(9).Referent(), ZeroSlot), End(7), End(9), Drop(1), Result]);
        Check("end of _9 during a hold of *_9.0", types, [.. behind, End(9), End(7), Drop(1), Result]);
    }

    [Fact]
    public void Every_way_to_a_block_has_the_same_owners()
    {
        MirType[] types = [MirType.Bool, Slot, Slot, Maybe];
        MirStatement[] start = [Set(1, new MirOperand.ConstBool(true)), .. NewSlot(2, 4)];
        const string Error = "do not match";
        Branch(null, [Drop(2)], [Set(3, Move(2)), Drop(3)], []);
        Branch(null, [Take(4, At(2, 0)), Drop(4)], [], [Drop(2)]); // The local stays live, whatever is left of it.
        Branch(Error, [Drop(2)], [], [Drop(2)]);
        Branch(Error, [], [Drop(2)], []);
        Branch(Error, [Drop(2)], [Set(3, Move(2))], [Drop(3)]);
        Branch(Error, [Set(3, Move(2))], [], [Drop(2)]);
        Branch(Error, [Take(4, At(2, 0))], [], [Drop(2)]);

        // A loop that moves in every round.
        Flow(
            "do not match [_2] expected by bb1",
            types,
            new MirBlock([.. start], new MirTerminator.Goto(new BlockId(1))),
            new MirBlock([Set(3, Move(2)), Drop(3)], new MirTerminator.CondBranch(Copy(At(1)), new BlockId(1), new BlockId(2))),
            new MirBlock([Result], new MirTerminator.Return()));

        void Branch(string? error, MirStatement[] ifTrue, MirStatement[] ifFalse, MirStatement[] end) => Flow(
            error,
            types,
            new MirBlock([.. start], new MirTerminator.CondBranch(Copy(At(1)), new BlockId(1), new BlockId(2))),
            new MirBlock([.. ifTrue], new MirTerminator.Goto(new BlockId(3))),
            new MirBlock([.. ifFalse], new MirTerminator.Goto(new BlockId(3))),
            new MirBlock([.. end, Result], new MirTerminator.Return()));
    }

    [Fact]
    public void Calls_pass_and_return_moved_structs()
    {
        // Slot Pass(Slot s): returns what it gets.
        MirType[] types = [Slot, Slot, Outer, RefSlot, Maybe, MirType.Reference(Maybe, false), InSlot];
        var pass = Method(1, Slot, [Slot], [], Block(Set(0, Move(1))));
        MirStatement[] start = NewSlot(1, 5);
        Call(null, pass, start, [Move(1)], At(2), [Drop(2)]);
        Call(null, pass, start, [ZeroSlot], At(2), [Drop(1), Drop(2)]);
        Call(null, pass, start, [Move(1)], At(1), [Drop(1)]);

        Call("copies _1 of type Struct(1)", pass, start, [Copy(At(1))], At(2), [Drop(1), Drop(2)]);
        Call("drop of _1, which is not live", pass, start, [Move(1)], At(2), [Drop(1), Drop(2)]);
        Call("returns without ending [_2]", pass, start, [Move(1)], At(2), []);
        Call("returns without ending [_1]", pass, start, [ZeroSlot], At(2), [Drop(2)]);
        Call("drops its result implicitly", pass, start, [Move(1)], null, []);
        Call("assignment to live owner _1", pass, start, [ZeroSlot], At(1), [Drop(1)]);
        Call("overwrites _3.0 of type Struct(1)", pass, [.. start, Set(3, new MirOperand.ConstZero(Outer))], [Move(1)], At(3, 0), [Drop(3)]);
        Call("move from _1 during a loan of _1.0", pass, [.. start, Borrow(6, At(1, 0), false)], [Move(1)], At(2), [End(6), Drop(2)]);

        var two = Method(1, MirType.Void, [Slot, Slot], [], Block(Drop(1), Drop(2)));
        Call("move from _1, which is not live", two, start, [Move(1), Move(1)], null, []);

        // The method itself.
        Call("returns without ending [_1]", Method(1, Slot, [Slot], [], Block(Set(0, ZeroSlot))), start, [Move(1)], At(2), [Drop(2)]);
        Call("return of _0, which is not live", Method(1, Slot, [Slot], [], Block(Drop(1))), start, [Move(1)], At(2), [Drop(2)]);
        Call("copies _1 of type Struct(1)", Method(1, Slot, [Slot], [], Block(Set(0, Copy(At(1))), Drop(1))), start, [Move(1)], At(2), [Drop(2)]);

        // Slot Change(ref Slot s): takes the whole, or a part of it, and gives something back.
        var target = At(1).Referent();
        MirStatement[] lend = [.. start, Borrow(4, At(1), true)];
        Call(null, Method(1, Slot, [RefSlot], [], Block(Take(0, target), new MirStatement.Replace(target, ZeroSlot), End(1))), lend, [Move(4)], At(2), [Drop(1), Drop(2)]);
        Call("takes *_1 of type Struct(1)", Method(1, Slot, [InSlot], [], Block(Take(0, target), End(1))), [.. start, Borrow(7, At(1), false)], [Move(7)], At(2), [Drop(1), Drop(2)]);

        // No reference to a part of a local gets out of the method.
        var refMaybe = MirType.Reference(Maybe, true);
        Expect(
            "returns a reference to _1.0, which does not outlive the method",
            Program(Classes, [], [Block(Result)], Method(1, refMaybe, [Slot], [], Block(Borrow(0, At(1, 0), true)))));
        Expect(null, Program(Classes, [], [Block(Result)], Method(1, refMaybe, [RefSlot], [], Block(Borrow(0, target.Field(new FieldId(0)), true), End(1)))));

        void Call(string? error, MirMethod callee, MirStatement[] before, MirOperand[] arguments, Place? destination, MirStatement[] after) => Expect(
            error,
            Program(
                Classes,
                types,
                [
                    new MirBlock([.. before], new MirTerminator.Call(new MethodId(1), [.. arguments], destination, new BlockId(1), null)),
                    Block([.. after, Result]),
                ],
                callee));
    }

    [Fact]
    public void Lowered_programs_have_the_same_types_and_operands()
    {
        // Before elaboration the scope ends instead of a drop, and the moves are not checked yet.
        Assert.Empty(Lowered(Set(1, ZeroSlot), Set(2, Move(1)), Set(2, Move(1)), End(1), End(2), Result));
        Assert.Contains("copies _1", Assert.Single(Lowered(Set(1, ZeroSlot), Set(2, Copy(At(1))), Result)), StringComparison.Ordinal);
        Assert.Contains("shares _1", Assert.Single(Lowered(Set(1, ZeroSlot), Assign(2, new MirRvalue.Share(At(1))), Result)), StringComparison.Ordinal);
        Assert.Contains("overwrites _3.0", Assert.Single(Lowered(Set(3, new MirOperand.ConstZero(Outer)), Set(At(3, 0), ZeroSlot), Result)), StringComparison.Ordinal);

        static ImmutableArray<string> Lowered(params MirStatement[] statements) => MirVerifier.CheckLowered(Program(Classes, [Slot, Slot, Outer], Block(statements)));
    }

    [Fact]
    public void The_printer_names_what_happens_to_a_moved_struct()
    {
        string text = MirPrinter.Print(Program(
            Classes,
            [Slot, Outer, Maybe],
            Block(Set(1, ZeroSlot), Set(2, new MirOperand.ConstZero(Outer)), new MirStatement.Replace(At(2, 0), Move(1)), Take(1, At(2, 0)), Take(3, At(1, 0)), Drop(3), Drop(1), Drop(2), Result)));
        Assert.Contains("struct Slot\n  0: Own<Node>? Value\n", text, StringComparison.Ordinal);
        Assert.Contains("    _1 = zero Val<Slot>\n", text, StringComparison.Ordinal);
        Assert.Contains("    replace _2.0 = move _1\n    _1 = take _2.0\n    _3 = take _1.0\n    drop _3\n    drop _1\n", text, StringComparison.Ordinal);
    }

    /// <summary>
    /// Random programs that are correct, and the same ones with one damage. Those that the verifier accepts run on a model heap, which
    /// notices each object that is freed twice, used after that, or never freed. SAFESHARP_MIR_SEED and SAFESHARP_MIR_COUNT as in
    /// <see cref="RandomMirTests"/>.
    /// </summary>
    [Fact]
    public void Random_programs_that_the_verifier_accepts_free_every_object_once()
    {
        int firstSeed = Setting("SAFESHARP_MIR_SEED", 0);
        int count = Setting("SAFESHARP_MIR_COUNT", 4_000);
        int accepted = 0;
        int ended = 0;
        for (int seed = firstSeed; seed < firstSeed + count; seed++)
        {
            var random = new Random(seed);
            var program = new Generator(random).Generate();
            Assert.True(MirVerifier.TryVerify(program, out _, out var errors), $"seed {seed}: {string.Join('\n', errors)}\n{MirPrinter.Print(program)}");
            ended += Run(program, seed);
            for (int i = 0; i < 10; i++)
            {
                var mutant = Damage(program, random);
                if (MirVerifier.TryVerify(mutant, out _, out _))
                {
                    accepted++;
                    Run(mutant, seed);
                }
            }
        }

        // Guards against programs that end early because of null, and against damages that are all harmless or all found.
        if (count >= 4_000)
        {
            Assert.InRange(ended, count, 2 * count);
            Assert.InRange(accepted, count, 8 * count);
        }

        static int Setting(string name, int defaultValue) =>
            Environment.GetEnvironmentVariable(name) is { Length: > 0 } value ? int.Parse(value, CultureInfo.InvariantCulture) : defaultValue;
    }

    /// <summary>Runs both ways through a program, and returns how many of them reach its end.</summary>
    private static int Run(MirProgram program, int seed)
    {
        int ended = 0;
        foreach (bool condition in new[] { false, true })
        {
            try
            {
                ended += new Machine(program.Methods[0], condition).Run() ? 1 : 0;
            }
            catch (ModelException e)
            {
                Assert.Fail($"seed {seed}: the verifier accepts a program where {e.Message}\n{MirPrinter.Print(program)}");
            }
        }

        return ended;
    }

    private static MirProgram Damage(MirProgram program, Random random)
    {
        var main = program.Methods[0];
        int block = random.Next(main.Blocks.Length);
        var statements = main.Blocks[block].Statements;
        int position = random.Next(statements.Length);
        var statement = statements[position];
        var others = main.Blocks[random.Next(main.Blocks.Length)].Statements;
        var changed = random.Next(8) switch
        {
            0 => statements.RemoveAt(position),
            1 => statements.Insert(random.Next(statements.Length + 1), statement),
            2 => statements.RemoveAt(position).Insert(random.Next(statements.Length), statement),
            3 => statements.Insert(position, others[random.Next(others.Length)]),
            4 => statements.Insert(position, Drop(random.Next(Generator.FirstOwner, Generator.Number))),
            5 => statements.SetItem(position, Renamed(statement, random.Next(Generator.FirstOwner, Generator.Number))),
            _ => statements.SetItem(position, Weakened(statement, random.Next(2) == 0)),
        };
        return program with
        {
            Methods = [main with { Blocks = main.Blocks.SetItem(block, main.Blocks[block] with { Statements = changed }) }],
        };

        // The same with another local, whose type often does not fit.
        static MirStatement Renamed(MirStatement statement, int local) => statement switch
        {
            MirStatement.Assign { Value: MirRvalue.Use { Operand: MirOperand.Move } } assign => assign with { Value = new MirRvalue.Use(Move(local)) },
            MirStatement.Assign { Value: MirRvalue.Take take } assign => assign with { Value = new MirRvalue.Take(new Place(new LocalId(local), take.Place.Path)) },
            MirStatement.Assign assign => assign with { Destination = new Place(new LocalId(local), assign.Destination.Path) },
            MirStatement.Replace replace => replace with { Destination = new Place(new LocalId(local), replace.Destination.Path) },
            MirStatement.Drop => Drop(local),
            _ => statement,
        };

        // The mistakes of a compiler that treats the struct as one that can be copied.
        static MirStatement Weakened(MirStatement statement, bool isShared) => statement switch
        {
            MirStatement.Replace replace => Set(replace.Destination, replace.Value),
            MirStatement.Assign { Value: MirRvalue.Use { Operand: MirOperand.Move move } } assign => assign with { Value = Read(new Place(move.Source), isShared) },
            MirStatement.Assign { Value: MirRvalue.Take take } assign => assign with { Value = Read(take.Place, isShared) },
            MirStatement.Assign { Value: MirRvalue.Use use } assign => new MirStatement.Replace(assign.Destination, use.Operand),
            _ => statement,
        };

        static MirRvalue Read(Place place, bool isShared) => isShared ? new MirRvalue.Share(place) : new MirRvalue.Use(Copy(place));
    }

    /// <summary>
    /// Creates programs with a branch in the middle. It knows which locals have something, and lends one place at a time, whose local
    /// nothing else uses then.
    /// </summary>
    private sealed class Generator(Random random)
    {
        public const int FirstOwner = 2;
        public const int Number = FirstOwner + 7;

        private static readonly MirType[] Owners = [Slot, Slot, Outer, Outer, Maybe, Maybe, Node];

        private readonly List<MirType> _types = [MirType.Bool, .. Owners, MirType.Int32];
        private readonly List<MirStatement> _statements = [];
        private HashSet<int> _live = [];

        /// <summary>The reference or hold that exists now, and the local that it depends on.</summary>
        private (int Local, int Root)? _loan;

        /// <summary>The one that lasts until both ways of the branch are together again.</summary>
        private (int Local, int Root)? _outerLoan;

        public MirProgram Generate()
        {
            Emit(Set(1, new MirOperand.ConstBool(true)));
            Add(12);
            var first = End(new MirTerminator.CondBranch(Copy(At(1)), new BlockId(1), new BlockId(2)));
            var (live, loan) = (_live, _loan);
            _outerLoan = loan;
            var branches = new MirBlock[2];
            for (int i = 0; i < branches.Length; i++)
            {
                _live = [.. live];
                Add(5);

                // Both ways end with the same locals.
                if (_loan != loan)
                {
                    EndLoan();
                }

                foreach (int local in _live.Except(live).ToArray())
                {
                    Emit(Drop(local));
                }

                foreach (int local in live.Except(_live).ToArray())
                {
                    Create(local);
                }

                (_live, _loan) = ([.. live], loan);
                Emit(Set(Number, One));
                branches[i] = End(new MirTerminator.Goto(new BlockId(3)));
            }

            _outerLoan = null;
            Add(5);
            EndLoan();
            foreach (int local in _live)
            {
                Emit(Drop(local));
            }

            Emit(Result);
            return Program(Classes, [.. _types], [first, .. branches, End(new MirTerminator.Return())]);
        }

        private void Emit(MirStatement statement) => _statements.Add(statement);

        private MirBlock End(MirTerminator terminator)
        {
            var block = new MirBlock([.. _statements], terminator);
            _statements.Clear();
            return block;
        }

        private void EndLoan()
        {
            if (_loan is { } loan)
            {
                Emit(MovedStructVerifierTests.End(loan.Local));
                _loan = null;
            }
        }

        private void Add(int count)
        {
            for (int i = 0; i < count; i++)
            {
                AddStatement();
            }
        }

        private void AddStatement()
        {
            int local = random.Next(FirstOwner, Number);
            if (_loan?.Root == local)
            {
                // Only the reference can use it now, and what a hold keeps is not changed at all.
                if (_loan.Value.Local is var reference && _types[reference - 1].IsReference && random.Next(3) > 0)
                {
                    Use(At(reference).Referent(), _types[reference - 1].Referent);
                }
                else if (_loan != _outerLoan)
                {
                    EndLoan();
                }

                return;
            }

            var type = _types[local - 1];
            if (!_live.Contains(local))
            {
                Create(local);
                return;
            }

            switch (random.Next(8))
            {
                case 0:
                    Emit(Drop(local));
                    _live.Remove(local);
                    break;
                case 1 when FreeLocal(type) is { } target:
                    Emit(Set(target, Move(local)));
                    _live.Remove(local);
                    _live.Add(target);
                    break;
                case 2 when type == Node && FreeLocal(Maybe) is { } target:
                    Emit(Assign(target, new MirRvalue.Wrap(new LocalId(local))));
                    _live.Remove(local);
                    _live.Add(target);
                    break;
                case 3 when _loan is null:
                    var (place, part) = PartOf(At(local), type);
                    bool isHold = part.IsOwner && random.Next(2) == 0;
                    _types.Add(isHold ? MirType.Hold : MirType.Reference(part, isExclusive: true));
                    Emit(Assign(_types.Count, isHold ? new MirRvalue.Hold(place.WithoutNonNull()) : new MirRvalue.Borrow(place, IsExclusive: true)));
                    _loan = (_types.Count, local);
                    break;
                default:
                    Use(At(local), type);
                    break;
            }
        }

        private int? FreeLocal(MirType type)
        {
            int[] free = [.. Enumerable.Range(FirstOwner, Owners.Length).Where(l => _types[l - 1] == type && !_live.Contains(l))];
            return free.Length == 0 ? null : free[random.Next(free.Length)];
        }

        /// <summary>A place that is or is in the given one. On the way to an object, it is often not null.</summary>
        private (Place Place, MirType Type) PartOf(Place place, MirType type)
        {
            while (random.Next(4) > 0)
            {
                if (type.IsNullable && type != Maybe)
                {
                    break;
                }

                if (type == Maybe)
                {
                    if (random.Next(3) > 0)
                    {
                        break;
                    }

                    (place, type) = (place.NonNull(), Node);
                }
                else if (type.Kind is MirTypeKind.Struct or MirTypeKind.Owner)
                {
                    var fields = Classes[type.Class.Index].Fields;
                    int field = random.Next(fields.Length);
                    (place, type) = (place.Field(new FieldId(field)), fields[field].Type);
                }
                else
                {
                    break;
                }
            }

            return (place, type);
        }

        /// <summary>Takes something out of a place, stores something there, or reads a number.</summary>
        private void Use(Place container, MirType containerType)
        {
            var (place, type) = PartOf(container, containerType);
            if (type == MirType.Int32)
            {
                Emit(random.Next(2) == 0 ? Set(place, One) : Set(Number, Copy(place)));
            }
            else if (!place.IsLocal && type != Node && type != Text && random.Next(2) == 0 && FreeLocal(type) is { } target)
            {
                Emit(Take(target, place));
                _live.Add(target);
            }
            else if (!place.IsLocal && type != Node)
            {
                int[] sources = [.. _live.Where(l => _types[l - 1] == type && l != container.Root.Index && l != _loan?.Root)];
                if (sources.Length > 0)
                {
                    Emit(new MirStatement.Replace(place, Move(sources[0])));
                    _live.Remove(sources[0]);
                }
                else
                {
                    Emit(new MirStatement.Replace(place, MirOperand.DefaultOf(type)));
                }
            }
        }

        /// <summary>Gives a local something that is new, or zero.</summary>
        private void Create(int local)
        {
            var type = _types[local - 1];
            _live.Add(local);
            if (type == Node)
            {
                Emit(NewNode(local)[0]);
            }
            else if (type == Maybe)
            {
                _types.Add(Node);
                Emit(NewNode(_types.Count)[0]);
                Emit(Assign(local, new MirRvalue.Wrap(new LocalId(_types.Count))));
            }
            else if (random.Next(5) == 0)
            {
                Emit(Set(local, new MirOperand.ConstZero(type)));
            }
            else
            {
                int inner = local;
                if (type == Outer)
                {
                    _types.Add(Slot);
                    inner = _types.Count;
                }

                _types.Add(Maybe);
                int value = _types.Count;
                Create(value);
                _live.Remove(value);
                Emit(Assign(inner, new MirRvalue.Construct(SlotId, [Move(value), One, NoText])));
                if (type == Outer)
                {
                    Emit(Assign(local, new MirRvalue.Construct(OuterId, [Move(inner), new MirOperand.ConstNull(Items)])));
                }
            }
        }
    }

    private sealed class ModelException(string message) : Exception(message);

    /// <summary>
    /// Memory in which every variable and every field is a cell. A cell has null if it is an owner without an object, and
    /// <see cref="Empty"/> if it has no value.
    /// </summary>
    private sealed class Machine(MirMethod method, bool condition)
    {
        private static readonly object Empty = new();

        private readonly Cell[] _locals = [.. method.Locals.Select(_ => new Cell { Value = Empty })];
        private readonly List<Object> _objects = [];

        private sealed class Cell
        {
            public object? Value { get; set; }

            public bool IsDead { get; set; }
        }

        private sealed class Object(Cell[] fields)
        {
            public Cell[] Fields { get; } = fields;

            public bool IsFreed { get; set; }
        }

        /// <summary>The value of a struct. Moving it gives it new cells, because a reference to the old ones is wrong then.</summary>
        private sealed record StructValue(Cell[] Fields);

        private sealed record Held(Cell Cell, object? Value);

        private sealed class NullException : Exception;

        /// <summary>Returns whether the program reached its end, and not null on the way to a place.</summary>
        public bool Run()
        {
            try
            {
                Execute(method.Blocks[0]);
                Execute(method.Blocks[condition ? 1 : 2]);
                Execute(method.Blocks[3]);
            }
            catch (NullException)
            {
                return false; // Nothing is freed.
            }

            Require(_objects.TrueForAll(o => o.IsFreed), "an object is never freed");
            return true;
        }

        private static void Require(bool condition, string message)
        {
            if (!condition)
            {
                throw new ModelException(message);
            }
        }

        private void Execute(MirBlock block)
        {
            foreach (var statement in block.Statements)
            {
                switch (statement)
                {
                    case MirStatement.Assign assign:
                        var value = Evaluate(assign.Value);
                        var cell = CellOf(assign.Destination);
                        Require(!HasObject(cell.Value), $"{assign.Destination} loses an object");
                        Store(cell, value);
                        break;
                    case MirStatement.Replace replace:
                        var stored = Evaluate(replace.Value);
                        var target = CellOf(replace.Destination);
                        Free(target.Value);
                        Store(target, stored);
                        break;
                    case MirStatement.Drop drop:
                        Free(Leave(_locals[drop.Owner.Index], Empty));
                        break;
                    case MirStatement.StorageDead dead:
                        var ended = Leave(_locals[dead.Local.Index], Empty);
                        Require(ended is not Held held || (!held.Cell.IsDead && ReferenceEquals(held.Cell.Value, held.Value)), "a hold does not keep its object");
                        break;
                    default:
                        throw new InvalidOperationException($"Unknown statement {statement.GetType().Name}.");
                }
            }
        }

        private Cell CellOf(Place place)
        {
            var cell = _locals[place.Root.Index];
            foreach (var projection in place.Path)
            {
                Require(!ReferenceEquals(cell.Value, Empty), $"{place} is used without a value");
                cell = projection switch
                {
                    MirProjection.Referent => (Cell)cell.Value!,
                    MirProjection.NonNull => cell.Value is null ? throw new NullException() : cell,
                    MirProjection.Field field => (cell.Value is Object o ? o.Fields : ((StructValue)cell.Value!).Fields)[field.Id.Index],
                    _ => throw new InvalidOperationException($"Unknown projection {projection}."),
                };
                Require(!cell.IsDead, $"{place} is used after its end");
            }

            return cell;
        }

        private object? Evaluate(MirRvalue value)
        {
            switch (value)
            {
                case MirRvalue.Use use:
                    return Evaluate(use.Operand);
                case MirRvalue.Share share:
                    return Copied(share.Place);
                case MirRvalue.Wrap wrap:
                    return Evaluate(new MirOperand.Move(wrap.Source));
                case MirRvalue.Take take:
                    var cell = CellOf(take.Place);
                    return Leave(cell, cell.Value is StructValue taken ? Zero(taken) : null);
                case MirRvalue.Borrow borrow:
                    return CellOf(borrow.Place);
                case MirRvalue.Hold hold:
                    var kept = CellOf(hold.Place);
                    return new Held(kept, kept.Value);
                case MirRvalue.Construct construct:
                    Cell[] fields = [.. construct.Fields.Select(f => new Cell { Value = Evaluate(f) })];
                    if (Classes[construct.Class.Index].IsStruct)
                    {
                        return new StructValue(fields);
                    }

                    _objects.Add(new Object(fields));
                    return _objects[^1];
                default:
                    throw new InvalidOperationException($"Unknown rvalue {value.GetType().Name}.");
            }
        }

        private object? Evaluate(MirOperand operand) => operand switch
        {
            MirOperand.Move move => Leave(_locals[move.Source.Index], Empty),
            MirOperand.Copy copy => Copied(copy.Place),
            MirOperand.ConstZero zero => Zero(Classes[zero.Type.Class.Index]),
            MirOperand.ConstNull => null,
            MirOperand.ConstInteger or MirOperand.ConstBool => 1,
            _ => throw new InvalidOperationException($"Unknown operand {operand.GetType().Name}."),
        };

        /// <summary>The same bits again, with the same objects in them.</summary>
        private object? Copied(Place place)
        {
            var value = CellOf(place).Value;
            Require(!ReferenceEquals(value, Empty), $"{place} is used without a value");
            return Again(value);

            static object? Again(object? value) => value is StructValue s ? new StructValue([.. s.Fields.Select(f => new Cell { Value = Again(f.Value) })]) : value;
        }

        /// <summary>Takes the value out of a cell, and leaves another one there.</summary>
        private static object? Leave(Cell cell, object? rest)
        {
            var value = cell.Value;
            Require(!ReferenceEquals(value, Empty), "something without a value is moved, dropped or ended");
            cell.Value = rest;
            return Moved(value);
        }

        private static object? Moved(object? value)
        {
            if (value is not StructValue old)
            {
                return value;
            }

            var moved = new StructValue([.. old.Fields.Select(f => new Cell { Value = Moved(f.Value) })]);
            Array.ForEach(old.Fields, f => f.IsDead = true);
            return moved;
        }

        /// <summary>The cells of the struct that was there before end.</summary>
        private static void Store(Cell cell, object? value)
        {
            Moved(cell.Value);
            cell.Value = value;
        }

        private static StructValue Zero(MirClass type) => new(
            [.. type.Fields.Select(f => new Cell { Value = f.Type.Kind == MirTypeKind.Struct ? Zero(Classes[f.Type.Class.Index]) : f.Type == MirType.Int32 ? 0 : null })]);

        private static StructValue Zero(StructValue like) => new(
            [.. like.Fields.Select(f => new Cell { Value = f.Value switch { StructValue inner => Zero(inner), int => 0, _ => null } })]);

        private static bool HasObject(object? value) => value is Object || (value is StructValue s && Array.Exists(s.Fields, f => HasObject(f.Value)));

        private static void Free(object? value)
        {
            if (value is Object freed)
            {
                Require(!freed.IsFreed, "an object is freed twice");
                freed.IsFreed = true;
            }

            foreach (var field in value switch { Object o => o.Fields, StructValue s => s.Fields, _ => [] })
            {
                Free(field.Value);
                field.IsDead = true;
            }
        }
    }

    private static Place At(int local, params int[] fields) => fields.Aggregate(new Place(new LocalId(local)), (place, field) => place.Field(new FieldId(field)));

    /// <summary>The number of the node in a place that can be null.</summary>
    private static Place NumberOf(Place node) => node.NonNull().Field(new FieldId(0));

    private static MirOperand Copy(Place place) => new MirOperand.Copy(place);

    private static MirOperand Move(int local) => new MirOperand.Move(new LocalId(local));

    private static MirStatement Assign(Place place, MirRvalue value) => new MirStatement.Assign(place, value);

    private static MirStatement Assign(int local, MirRvalue value) => Assign(At(local), value);

    private static MirStatement Set(Place place, MirOperand value) => Assign(place, new MirRvalue.Use(value));

    private static MirStatement Set(int local, MirOperand value) => Set(At(local), value);

    private static MirStatement Take(int local, Place place) => Assign(local, new MirRvalue.Take(place));

    private static MirStatement Borrow(int reference, Place place, bool isExclusive) => Assign(reference, new MirRvalue.Borrow(place, isExclusive));

    private static MirStatement Lend(int reference, Place place) => Assign(reference, new MirRvalue.Borrow(place, IsExclusive: true, IsLent: true));

    private static MirStatement End(int reference) => new MirStatement.StorageDead(new LocalId(reference));

    private static MirStatement Drop(int owner) => new MirStatement.Drop(new LocalId(owner));

    private static MirBlock Block(params MirStatement[] statements) => new([.. statements], new MirTerminator.Return());

    /// <summary>A node with nothing in it, in a local that is never null.</summary>
    private static MirStatement[] NewNode(int local) => [Assign(local, new MirRvalue.Construct(NodeId, [One, Nothing, ZeroSlot]))];

    /// <summary>A struct whose owner is null at run time, which the verifier does not know.</summary>
    private static MirStatement[] NewSlot(int local, int value) =>
        [Set(value, Nothing), Assign(local, new MirRvalue.Construct(SlotId, [Move(value), One, NoText]))];

    /// <summary>Checks a field <c>F</c> of a new struct <c>S</c> with the number 4.</summary>
    private static void CheckField(string? error, MirType type, params MirClass[] more) => Expect(
        error,
        Program([.. Classes, new MirClass(new ClassId(4), "S", [new MirField("F", type)], IsStruct: true), .. more], [], Block(Result)));

    /// <param name="types">Of the locals after the return value, which is an int.</param>
    private static void Check(string? error, MirType[] types, params MirStatement[] statements) => Check(error, types, [], statements);

    private static void Check(string? error, MirType[] types, MirClass[] more, params MirStatement[] statements) =>
        Expect(error, Program([.. Classes, .. more], types, Block(statements)));

    private static void Flow(string? error, MirType[] types, params MirBlock[] blocks) => Expect(error, Program(Classes, types, blocks));

    private static MirProgram Program(ImmutableArray<MirClass> classes, MirType[] types, params MirBlock[] blocks) => Program(classes, types, blocks, []);

    private static MirProgram Program(ImmutableArray<MirClass> classes, MirType[] types, MirBlock[] blocks, params MirMethod[] others) =>
        new(classes, [Method(0, MirType.Int32, [], types, blocks), .. others], new MethodId(0));

    private static MirMethod Method(int id, MirType returned, MirType[] parameters, MirType[] locals, params MirBlock[] blocks) => new(
        new MethodId(id),
        $"Program.M{id}()",
        returned,
        parameters.Length,
        [
            new MirLocal(LocalId.Return, returned, MirLocalKind.Return, null),
            .. parameters.Concat(locals).Select((type, i) => new MirLocal(new LocalId(i + 1), type, i < parameters.Length ? MirLocalKind.Parameter : MirLocalKind.User, $"v{i + 1}")),
        ],
        [.. blocks]);

    /// <param name="error">
    /// A part of the first error, or null if the program is valid. The first one, so that a program that is invalid for another reason as
    /// well does not pass.
    /// </param>
    private static void Expect(string? error, MirProgram program)
    {
        MirVerifier.TryVerify(program, out _, out var errors);
        string found = errors.FirstOrDefault("no error");
        Assert.True(error is null ? errors.IsEmpty : found.Contains(error, StringComparison.Ordinal), $"expected '{error ?? "no error"}' but found '{found}'");
    }
}

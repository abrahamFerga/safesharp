using SafeSharp.IR;

namespace SafeSharp.UnitTests;

/// <summary>Hand-built MIR with numbers, texts, structs, owners in fields and references to references.</summary>
public class MirVerifierExtensionTests
{
    private static readonly MirType Box = MirType.Owner(new ClassId(0));
    private static readonly MirType Pair = MirType.Owner(new ClassId(1));
    private static readonly MirType Point = MirType.Struct(new ClassId(2));
    private static readonly MirType Node = MirType.Owner(new ClassId(3));
    private static readonly MirType Maybe = MirType.Nullable(Node);
    private static readonly MirStatement Zero = Set(0, MirOperand.ConstInt32(0));

    private const int Spare = 5;

    private static readonly MirClass[] Classes =
    [
        new(new ClassId(0), "Box", [new MirField("Value", MirType.Int32), new MirField("Name", MirType.String)]),
        new(new ClassId(1), "Pair", [new MirField("First", Box), new MirField("Second", Box)]),
        new(new ClassId(2), "Point", [new MirField("X", MirType.Double), new MirField("Flag", MirType.Bool)], IsStruct: true),
        new(new ClassId(3), "Node", [new MirField("Number", MirType.Int32), new MirField("Next", Maybe)]),
        new(new ClassId(4), "Tag", [new MirField("Text", MirType.Nullable(MirType.String)), new MirField("Size", MirType.Int32)], IsStruct: true),
        new(new ClassId(5), "Outer", [new MirField("Size", MirType.Int32), new MirField("Inner", MirType.Struct(new ClassId(4)))], IsStruct: true),
    ];

    private static readonly MirOperand[] BoxFields = [MirOperand.ConstInt32(1), new MirOperand.ConstString("a")];

    [Theory]
    [InlineData(MirTypeKind.Char, 0, true)]
    [InlineData(MirTypeKind.Char, 65_535, true)]
    [InlineData(MirTypeKind.Char, 65_536, false)]
    [InlineData(MirTypeKind.Char, -1, false)]
    [InlineData(MirTypeKind.SByte, -128, true)]
    [InlineData(MirTypeKind.SByte, 128, false)]
    [InlineData(MirTypeKind.Byte, 255, true)]
    [InlineData(MirTypeKind.Byte, 256, false)]
    [InlineData(MirTypeKind.Int32, int.MinValue, true)]
    [InlineData(MirTypeKind.Int32, int.MaxValue + 1L, false)]
    [InlineData(MirTypeKind.UInt32, uint.MaxValue, true)]
    [InlineData(MirTypeKind.UInt32, -1, false)]
    [InlineData(MirTypeKind.Int64, long.MinValue, true)]
    [InlineData(MirTypeKind.UInt64, -1, true)] // The bits of the largest one.
    [InlineData(MirTypeKind.Bool, 1, false)]
    [InlineData(MirTypeKind.Double, 1, false)]
    public void Checks_the_range_of_integer_constants(MirTypeKind kind, long value, bool isValid)
    {
        var type = new MirType(kind);
        Check(isValid ? null : "is not a value of type", [type], Set(1, new MirOperand.ConstInteger(type, value)), Zero);
    }

    [Fact]
    public void Checks_floating_constants()
    {
        Check(null, [MirType.Single], Set(1, new MirOperand.ConstFloating(MirType.Single, 0.5)), Zero);
        Check(null, [MirType.Single], Set(1, new MirOperand.ConstFloating(MirType.Single, double.NaN)), Zero);
        Check("unknown operand", [MirType.Single], Set(1, new MirOperand.ConstFloating(MirType.Single, 0.1)), Zero);
        Check("unknown operand", [MirType.Int32], Set(1, new MirOperand.ConstFloating(MirType.Int32, 1)), Zero);
        Check("unknown operand", [MirType.String], Set(1, new MirOperand.ConstString(null!)), Zero);
        Check("unknown operand", [Box], Set(1, new MirOperand.ConstZero(Box)), Zero);
        Check("unknown operand", [MirType.String], Set(1, new MirOperand.ConstZero(MirType.String)), Zero);
    }

    [Fact]
    public void Checks_operators()
    {
        var byteValue = new MirOperand.ConstInteger(MirType.Byte, 1);
        var unsigned = new MirOperand.ConstInteger(MirType.UInt32, 1);
        var wide = new MirOperand.ConstInteger(MirType.Int64, 1);
        var one = MirOperand.ConstInt32(1);
        var real = new MirOperand.ConstFloating(MirType.Double, 1);
        var yes = new MirOperand.ConstBool(true);
        var text = new MirOperand.ConstString("a");

        Binary(null, MirType.UInt32, MirBinaryOperator.Divide, unsigned, unsigned);
        Binary(null, MirType.Int64, MirBinaryOperator.ShiftLeft, wide, one);
        Binary(null, MirType.Bool, MirBinaryOperator.Equal, text, text);
        Binary(null, MirType.Bool, MirBinaryOperator.Xor, yes, yes);
        Binary(null, MirType.Bool, MirBinaryOperator.LessThan, byteValue, byteValue);
        Binary("Add of Byte", MirType.Byte, MirBinaryOperator.Add, byteValue, byteValue);
        Binary("Add of Bool", MirType.Bool, MirBinaryOperator.Add, yes, yes);
        Binary("Add of String", MirType.String, MirBinaryOperator.Add, text, text);
        Binary("And of Double", MirType.Double, MirBinaryOperator.And, real, real);
        Binary("ShiftLeft of Double", MirType.Double, MirBinaryOperator.ShiftLeft, real, one);
        Binary("shift count expected Int32 but found Int64", MirType.Int64, MirBinaryOperator.ShiftLeft, wide, wide);
        Binary("operands expected Int32 but found UInt32", MirType.Int32, MirBinaryOperator.Multiply, one, unsigned);
        Binary("LessThan of Bool", MirType.Bool, MirBinaryOperator.LessThan, yes, yes);
        Binary("LessThan of String", MirType.Bool, MirBinaryOperator.LessThan, text, text);
        Binary("Equal of Struct(2)", MirType.Bool, MirBinaryOperator.Equal, new MirOperand.ConstZero(Point), new MirOperand.ConstZero(Point));

        Unary(null, MirType.Double, MirUnaryOperator.SquareRoot, real);
        Unary(null, MirType.Int64, MirUnaryOperator.Negate, wide);
        Unary("SquareRoot of Int32", MirType.Int32, MirUnaryOperator.SquareRoot, one);
        Unary("Negate of UInt32", MirType.UInt32, MirUnaryOperator.Negate, unsigned);
        Unary("Complement of Double", MirType.Double, MirUnaryOperator.Complement, real);
        Unary("Not of Int32", MirType.Int32, MirUnaryOperator.Not, one);

        Check(null, [MirType.Single], Assign(1, new MirRvalue.Convert(one, MirType.Single)), Zero);
        Check("converts Bool to Int32", [MirType.Int32], Assign(1, new MirRvalue.Convert(yes, MirType.Int32)), Zero);
        Check("converts Int32 to Bool", [MirType.Bool], Assign(1, new MirRvalue.Convert(one, MirType.Bool)), Zero);

        static void Binary(string? error, MirType type, MirBinaryOperator @operator, MirOperand left, MirOperand right) =>
            Check(error, [type], Assign(1, new MirRvalue.Binary(@operator, left, right)), Zero);
        static void Unary(string? error, MirType type, MirUnaryOperator @operator, MirOperand operand) =>
            Check(error, [type], Assign(1, new MirRvalue.Unary(@operator, operand)), Zero);
    }

    [Fact]
    public void Checks_the_construction_of_objects_and_structs()
    {
        MirOperand[] point = [new MirOperand.ConstFloating(MirType.Double, 1), new MirOperand.ConstBool(true)];
        Check(null, [Point], Assign(1, new MirRvalue.Construct(new ClassId(2), [.. point])), Zero);
        Check(null, [Point], Set(1, new MirOperand.ConstZero(Point)), Assign(new Place(new LocalId(1)).Field(new FieldId(1)), new MirRvalue.Use(point[1])), Zero);
        Check("wrong number of field values for Point", [Point], Assign(1, new MirRvalue.Construct(new ClassId(2), [point[0]])), Zero);
        Check("wrong number of field values for Point", [Point], Assign(1, new MirRvalue.Construct(new ClassId(2), default)), Zero);
        Check("field Flag of Point expected Bool but found Double", [Point], Assign(1, new MirRvalue.Construct(new ClassId(2), [point[0], point[0]])), Zero);
        Check("_1 may be read before initialization", [Point, Point], Set(2, new MirOperand.Copy(new Place(new LocalId(1)))), Zero);
        Check("overwrites _1.0 of type Owner(0)", [Pair, Box], [.. NewPair(1, 2), NewBox(2), Assign(PartOf(1, 0), new MirRvalue.Use(Move(2))), Drop(1), Zero]);
    }

    [Fact]
    public void Checks_replaced_owners()
    {
        var replace = new MirStatement.Replace(PartOf(1, 0), Move(2));
        Check(null, [Pair, Box], [.. NewPair(1, 2), NewBox(2), replace, Drop(1), Zero]);
        Check("move from _2, which is not live", [Pair, Box], [.. NewPair(1, 2), replace, Drop(1), Zero]);
        Check("write to _1, which is not live", [Pair, Box], NewBox(2), replace, Zero);
        Check("replaces _1 of type Owner(1)", [Pair, Box], [.. NewPair(1, 2), new MirStatement.Replace(new Place(new LocalId(1)), Move(2)), Zero]);
        Check("replaces _1.0 of type Int32", [Box], NewBox(1), new MirStatement.Replace(PartOf(1, 0), MirOperand.ConstInt32(1)), Drop(1), Zero);
        Check("replacement expected Owner(0) but found Int32", [Pair, Box], [.. NewPair(1, 2), new MirStatement.Replace(PartOf(1, 0), MirOperand.ConstInt32(1)), Drop(1), Zero]);

        var exclusive = MirType.Reference(Box, isExclusive: true);
        var shared = MirType.Reference(Box, isExclusive: false);
        Check(null, [Box, exclusive, Box], NewBox(1), Borrow(2, new Place(new LocalId(1)), true), NewBox(3), ReplaceReferent(2, 3), End(2), Drop(1), Zero);
        Check("writes to *_2, which is read-only", [Box, shared, Box], NewBox(1), Borrow(2, new Place(new LocalId(1)), false), NewBox(3), ReplaceReferent(2, 3), End(2), Drop(1), Zero);
        Check(
            "write to _1.0 during a loan of _1.0.0",
            [Pair, Box, MirType.Reference(MirType.Int32, isExclusive: false)],
            [.. NewPair(1, 2), NewBox(2), Borrow(3, PartOf(1, 0).Field(new FieldId(0)), false), replace, End(3), Drop(1), Zero]);

        static MirStatement ReplaceReferent(int reference, int value) => new MirStatement.Replace(new Place(new LocalId(reference)).Referent(), Move(value));
    }

    [Fact]
    public void Loans_of_separate_fields_do_not_conflict()
    {
        var reference = MirType.Reference(Box, isExclusive: true);
        var copy = Set(0, new MirOperand.Copy(PartOf(1, 1).Field(new FieldId(0))));
        Check(null, [Pair, Box, reference, reference], [.. NewPair(1, 2), Borrow(3, PartOf(1, 0), true), Borrow(4, PartOf(1, 1), true), End(4), End(3), Drop(1), Zero]);
        Check(null, [Pair, Box, reference], [.. NewPair(1, 2), Borrow(3, PartOf(1, 0), true), copy, End(3), Drop(1)]);
        Check("conflicts with the one of _1.0", [Pair, Box, reference, reference], [.. NewPair(1, 2), Borrow(3, PartOf(1, 0), true), Borrow(4, PartOf(1, 0), true), End(4), End(3), Drop(1), Zero]);
        Check("read of _1.1.0 during an exclusive loan of _1.1", [Pair, Box, reference], [.. NewPair(1, 2), Borrow(3, PartOf(1, 1), true), copy, End(3), Drop(1)]);
        Check("drop of _1 during a loan of _1.0", [Pair, Box, reference], [.. NewPair(1, 2), Borrow(3, PartOf(1, 0), true), Drop(1), End(3), Zero]);
    }

    [Fact]
    public void Checks_reborrowed_references()
    {
        var reference = MirType.Reference(MirType.Int32, isExclusive: true);
        var value = new Place(new LocalId(1));
        var first = new Place(new LocalId(2)).Referent();
        MirStatement[] start = [Set(1, MirOperand.ConstInt32(1)), Borrow(2, value, true), Borrow(3, first, true)];
        Check(null, [MirType.Int32, reference, reference], [.. start, End(3), Assign(first, new MirRvalue.Use(MirOperand.ConstInt32(2))), End(2), Zero]);
        Check(null, [MirType.Int32, reference, reference], [.. start, new MirStatement.WriteLineEnd(), End(3), End(2), Zero]);
        Check("write to *_2 during a loan of *_2", [MirType.Int32, reference, reference], [.. start, Assign(first, new MirRvalue.Use(MirOperand.ConstInt32(2))), End(3), End(2), Zero]);

        // The second reference keeps the loan of the variable after the first one has ended.
        var write = Assign(value, new MirRvalue.Use(MirOperand.ConstInt32(2)));
        Check(null, [MirType.Int32, reference, reference], [.. start, End(2), End(3), write, Zero]);
        Check("write to _1 during a loan of _1", [MirType.Int32, reference, reference], [.. start, End(2), write, End(3), Zero]);
        Check("write to _1 during a loan of _1", [MirType.Int32, reference, reference], [.. start, End(3), write, End(2), Zero]);
        Check("read of _2, which is not live", [MirType.Int32, reference, reference], [.. start, End(2), Set(0, new MirOperand.Copy(first)), End(3)]);
        Check("borrow of _2, which is not live", [MirType.Int32, reference, reference], start[0], start[2], End(3), Zero);
    }

    [Fact]
    public void Checks_returned_references()
    {
        var a = new Place(new LocalId(1)).Referent();
        var b = new Place(new LocalId(2)).Referent();
        MirStatement[] ends = [End(2), End(1)];

        // static ref int First(ref int a, scoped ref int b) => ref a;
        CheckReturned(null, [Borrow(0, a, true), .. ends]);
        CheckReturned("returns a reference to *_2, which does not outlive the method", [Borrow(0, b, true), .. ends]);
        CheckReturned("returns a reference to _3, which does not outlive the method",
            [Set(3, MirOperand.ConstInt32(1)), Borrow(0, new Place(new LocalId(3)), true), .. ends]);

        // A reference that the method borrows from a parameter keeps that parameter's loans.
        CheckReturned(null, [Borrow(4, a, true), Borrow(0, new Place(new LocalId(4)).Referent(), true), End(4), .. ends]);
        CheckReturned("returns a reference to *_2, which does not outlive the method",
            [Borrow(4, b, true), Borrow(0, new Place(new LocalId(4)).Referent(), true), End(4), .. ends]);
        CheckReturned("_4 can only be bound by a borrow", [Borrow(4, a, true), Set(4, Move(4)), End(4), Borrow(0, a, true), .. ends]);
        CheckReturned("return of _0, which is not live", [.. ends]);

        // The caller: the result holds the loan of n, which is behind the parameter that is not scoped, but not that of r.
        var n = new Place(new LocalId(1));
        var r = new Place(new LocalId(2));
        var x = new Place(new LocalId(5)).Referent();
        MirStatement[] call = [Set(1, MirOperand.ConstInt32(1)), Set(2, MirOperand.ConstInt32(2)), Borrow(3, n, true), Borrow(4, r, true)];
        MirStatement write(Place place) => Set(place, MirOperand.ConstInt32(3));
        CheckCaller(null, call, [write(r), write(x), End(5), write(n)]);
        CheckCaller("write to _1 during a loan of _1", call, [write(n), write(x), End(5)]);
        CheckCaller("read of _3, which is not live", call, [Set(1, new MirOperand.Copy(new Place(new LocalId(3)).Referent())), End(5)]);
        CheckCaller("read of _1 during an exclusive loan of _1", call, [Set(0, new MirOperand.Copy(n)), write(x), End(5)]);
    }

    [Fact]
    public void Checks_lent_objects()
    {
        var lentNode = MirType.Reference(Node, isExclusive: true, isLent: true);
        var lentMaybe = MirType.Reference(Maybe, isExclusive: true, isLent: true);
        MirType[] types = [Node, lentMaybe, MirType.Reference(Maybe, isExclusive: true), lentNode, Maybe];
        var node = new Place(new LocalId(1));
        var lendNull = Assign(2, new MirRvalue.LendNull(Maybe, IsExclusive: true));

        // A lent reference changes the parts of the object, but never the owner.
        Check(null, types, NewNode(1), Lend(4, node), Set(ReferentPart(4, 0), MirOperand.ConstInt32(5)), End(4), Drop(1), Zero);
        Check(null, types, NewNode(1), Lend(2, node, isWidened: true), End(2), Drop(1), Zero);
        Check(null, types, lendNull, End(2), Zero);
        Check("writes to *_4, which is a lent object", types, NewNode(1), NewNode(5), Lend(4, node), new MirStatement.Replace(new Place(new LocalId(4)).Referent(), Move(5)), End(4), Drop(1), Zero);
        Check("takes *_2", types, lendNull, Assign(5, new MirRvalue.Take(new Place(new LocalId(2)).Referent())), End(2), Zero);
        Check("*_2 cannot be borrowed", types, lendNull, Borrow(3, new Place(new LocalId(2)).Referent(), true), End(3), End(2), Zero);
        Check("lends null of type Owner(3)", types, Assign(4, new MirRvalue.LendNull(Node, IsExclusive: true)), End(4), Zero);
        Check("_1 cannot be borrowed", [MirType.Int32, lentNode], Assign(2, new MirRvalue.Borrow(new Place(new LocalId(1)), true, IsLent: true)), Zero);
        Check("has invalid type", [MirType.Reference(MirType.Int32, true, isLent: true)], Zero);

        // The owner stays where it is while the lent reference is live.
        Check("drop of _1 during a loan of _1", types, NewNode(1), Lend(4, node), Drop(1), End(4), Zero);
    }

    /// <summary>
    /// A method that gets a lent object as <c>this</c> changes its parts, but leaves it in its place, however it reaches it, see
    /// ADR-0025.
    /// </summary>
    [Fact]
    public void Checks_that_a_method_leaves_its_object_in_its_place()
    {
        var self = new Place(new LocalId(1)).Referent();
        var next = ReferentPart(1, 1);
        var maybe = new Place(new LocalId(3)).Referent();
        var nothing = new MirOperand.ConstNull(Maybe);
        MirStatement Five(Place place) => Set(place, MirOperand.ConstInt32(5));

        // The parts of the object are places of their own.
        CheckMethod(null, [Five(ReferentPart(1, 0)), new MirStatement.Replace(next, nothing)]);
        CheckMethod(null, [Assign(6, new MirRvalue.Take(next)), new MirStatement.Replace(next, Move(6))]);
        CheckMethod(null, [Borrow(5, next, true), new MirStatement.Replace(new Place(new LocalId(5)).Referent(), nothing), End(5)]);
        CheckMethod(null, [Borrow(8, self, false), End(8)]);

        CheckMethod("writes to *_1, which is a lent object", [NewNode(2), new MirStatement.Replace(self, Move(2))]);
        CheckMethod("takes *_1", [Assign(6, new MirRvalue.Take(self)), Drop(6)]);
        CheckMethod("*_1 cannot be borrowed", [NewNode(2), Borrow(4, self, true), new MirStatement.Replace(new Place(new LocalId(4)).Referent(), Move(2)), End(4)]);
        CheckMethod("*_1 cannot be borrowed", [Assign(5, new MirRvalue.Borrow(self, IsExclusive: true, IsWidened: true)), End(5)]);
        CheckMethod("*_8 cannot be borrowed", [Borrow(8, self, false), Lend(7, new Place(new LocalId(8)).Referent()), End(7), End(8)]);

        // The same through a reference that widens the object, that then moves on to a part, or that starts at a part.
        MirStatement[] widened = [Lend(3, self, isWidened: true)];
        MirStatement[] rebound = [.. widened, new MirStatement.Rebind(new LocalId(3), maybe.NonNull().Field(new FieldId(1)))];
        MirStatement[] part = [Lend(3, next)];
        foreach (var start in new[] { widened, rebound, part })
        {
            CheckMethod(null, [.. start, Five(maybe.NonNull().Field(new FieldId(0))), End(3)]);
            CheckMethod(null, [.. start, Lend(7, maybe.NonNull()), Five(ReferentPart(7, 0)), End(7), End(3)]);
            CheckMethod("writes to *_3, which is a lent object", [.. start, new MirStatement.Replace(maybe, nothing), End(3)]);
            CheckMethod("writes to *_3!, which is a lent object", [.. start, NewNode(2), new MirStatement.Replace(maybe.NonNull(), Move(2)), End(3)]);
            CheckMethod("takes *_3", [.. start, Assign(6, new MirRvalue.Take(maybe)), Drop(6), End(3)]);
            CheckMethod("*_3 cannot be borrowed", [.. start, Borrow(5, maybe, true), End(5), End(3)]);
            CheckMethod("*_3! cannot be borrowed", [.. start, Borrow(4, maybe.NonNull(), true), End(4), End(3)]);
        }
    }

    [Fact]
    public void Checks_that_a_call_leaves_a_lent_object_in_its_place()
    {
        const string PlaceExpected = "argument 0 expected ExclusiveReference(Owner(3)) but found LentExclusiveReference(Owner(3))";
        const string ObjectExpected = "argument 0 expected LentExclusiveReference(Owner(3)) but found ExclusiveReference(Owner(3))";
        var self = new Place(new LocalId(1)).Referent();

        // Node.Change passes its object on: to itself, or to Program.Fill, which replaces what is in the place that it gets.
        CheckMethod(null, [Lend(7, self)], callee: 1, argument: 7);
        CheckMethod("*_1 cannot be borrowed", [Borrow(4, self, true)], callee: 2, argument: 4);
        CheckMethod(PlaceExpected, [Lend(7, self)], callee: 2, argument: 7);
        CheckMethod(PlaceExpected, [], callee: 2, argument: 1);

        // Main calls Node.Change on an object that it has only lent, and uses this object again afterwards.
        var lent = new Place(new LocalId(2)).Referent();
        CheckCall(null, LentNode, LentNode, new MirRvalue.Borrow(lent, IsExclusive: true, IsLent: true));
        CheckCall("*_2 cannot be borrowed", PlaceOfNode, PlaceOfNode, new MirRvalue.Borrow(lent, IsExclusive: true));
        CheckCall(PlaceExpected, PlaceOfNode, LentNode, new MirRvalue.Borrow(lent, IsExclusive: true, IsLent: true));
        CheckCall(ObjectExpected, LentNode, PlaceOfNode, new MirRvalue.Borrow(new Place(new LocalId(1)), IsExclusive: true));
    }

    [Fact]
    public void Checks_that_no_method_returns_its_object_as_a_place()
    {
        var self = new Place(new LocalId(1)).Referent();
        MirProgram Program(MirType returned, MirRvalue value)
        {
            var program = CallProgram(LentNode, LentNode, new MirRvalue.Borrow(new Place(new LocalId(2)).Referent(), IsExclusive: true, IsLent: true), [], null, 0);
            var method = new MirMethod(
                new MethodId(3),
                "Node.Self()",
                returned,
                ParameterCount: 1,
                [new MirLocal(LocalId.Return, returned, MirLocalKind.Return, null), new MirLocal(new LocalId(1), LentNode, MirLocalKind.Parameter, "this")],
                [new MirBlock([Assign(0, value), End(1)], new MirTerminator.Return())]);
            return program with { Methods = program.Methods.Add(method) };
        }

        Expect(null, Program(LentNode, new MirRvalue.Borrow(self, IsExclusive: true, IsLent: true)));
        Expect(null, Program(MirType.Reference(Node, isExclusive: false), new MirRvalue.Borrow(self, IsExclusive: false)));
        Expect("*_1 cannot be borrowed", Program(PlaceOfNode, new MirRvalue.Borrow(self, IsExclusive: true)));
        Expect("assignment expected ExclusiveReference(Owner(3)) but found LentExclusiveReference(Owner(3))", Program(PlaceOfNode, new MirRvalue.Borrow(self, IsExclusive: true, IsLent: true)));
    }

    [Fact]
    public void Checks_arrays_of_objects()
    {
        MirType[] types = [MirType.Array(Maybe), MirType.Int32, Node, Maybe];
        var element = new Place(new LocalId(1)).Element(new LocalId(2));
        MirStatement[] start = [Assign(1, new MirRvalue.AllocateArray(Maybe, MirOperand.ConstInt32(2))), Set(2, MirOperand.ConstInt32(1)), NewNode(3), Assign(4, new MirRvalue.Wrap(new LocalId(3)))];

        // An object moves into an element and frees the one before. A part of it is used in place.
        Check(null, types, [.. start, new MirStatement.Replace(element, Move(4)), Set(element.NonNull().Field(new FieldId(0)), MirOperand.ConstInt32(5)), Drop(1), Zero]);

        // Nothing leaves a gap in an array: neither an element nor a part of the object in it can be taken out.
        Check("takes _1[_2]", types, [.. start, new MirStatement.Replace(element, Move(4)), Assign(4, new MirRvalue.Take(element)), Drop(4), Drop(1), Zero]);
        Check("takes _1[_2]!.1", types, [.. start, new MirStatement.Replace(element, Move(4)), Assign(4, new MirRvalue.Take(element.NonNull().Field(new FieldId(1)))), Drop(4), Drop(1), Zero]);

        // A new array has null in every element, so the elements must be able to be null.
        Check("has invalid type", [MirType.Array(Node)], Zero);

        // A hold of an element forbids replacing any element of the array, because two indexes can be equal. What is in
        // the objects can still change.
        var other = new Place(new LocalId(1)).Element(new LocalId(5));
        MirType[] held = [.. types, MirType.Int32, MirType.Hold, MirType.Reference(Maybe, isExclusive: true)];
        MirStatement[] hold = [.. start, new MirStatement.Replace(element, Move(4)), Set(5, MirOperand.ConstInt32(1)), Assign(6, new MirRvalue.Hold(element))];
        Check(null, held, [.. hold, Set(other.NonNull().Field(new FieldId(0)), MirOperand.ConstInt32(5)), End(6), Drop(1), Zero]);
        Check("exclusive borrow of _1[_5] during a hold of _1[_2]", held, [.. hold, Borrow(7, other, true), End(7), End(6), Drop(1), Zero]);
        Check("write to _1[_5] during a hold of _1[_2]", held, [.. hold, new MirStatement.Replace(other, new MirOperand.ConstNull(Maybe)), End(6), Drop(1), Zero]);
        Check(
            "hold of _1[_2] conflicts with the loan of _1[_5]",
            held,
            [.. start, new MirStatement.Replace(element, Move(4)), Set(5, MirOperand.ConstInt32(1)), Borrow(7, other, true), Assign(6, new MirRvalue.Hold(element)), End(6), End(7), Drop(1), Zero]);
    }

    /// <summary>What the indexers and the loops of collections do with an element, see ADR-0021.</summary>
    [Fact]
    public void Checks_lent_elements()
    {
        var lent = MirType.Reference(Node, isExclusive: true, isLent: true);
        MirType[] types = [MirType.Array(Maybe), MirType.Int32, Node, Maybe, lent, MirType.Reference(MirType.Array(Maybe), isExclusive: true)];
        var array = new Place(new LocalId(1));
        var element = array.Element(new LocalId(2));
        var through = new Place(new LocalId(6)).Referent().Element(new LocalId(2));
        MirStatement[] start = [Assign(1, new MirRvalue.AllocateArray(Maybe, MirOperand.ConstInt32(2))), Set(2, MirOperand.ConstInt32(1)), NewNode(3), Assign(4, new MirRvalue.Wrap(new LocalId(3))), new MirStatement.Replace(element, Move(4))];
        MirStatement Lend(Place place) => Assign(5, new MirRvalue.Borrow(place, IsExclusive: true, IsLent: true));
        var clear = new MirStatement.Replace(element, new MirOperand.ConstNull(Maybe));

        // Only an object can be lent, and a check for null leads to it. The array stays as it is until the loan ends.
        Check(null, types, [.. start, Lend(element.NonNull()), Set(ReferentPart(5, 0), MirOperand.ConstInt32(5)), End(5), clear, Drop(1), Zero]);
        Check("assignment expected LentExclusiveReference(Owner(3)) but found LentExclusiveReference(Nullable(Owner(3)))", types, [.. start, Lend(element), End(5), Drop(1), Zero]);
        Check("write to _1[_2] during a loan of _1[_2]!", types, [.. start, Lend(element.NonNull()), clear, End(5), Drop(1), Zero]);
        Check("drop of _1 during a loan of _1[_2]!", types, [.. start, Lend(element.NonNull()), Drop(1), End(5), Zero]);
        Check("_5 is not an owner", types, [.. start, Lend(element.NonNull()), Set(3, Move(5)), Drop(3), Drop(1), Zero]);

        // The same through a reference to the array, as the methods of a collection have it.
        Check(null, types, [.. start, Borrow(6, array, true), Lend(through.NonNull()), Set(ReferentPart(5, 0), MirOperand.ConstInt32(5)), End(5), End(6), Drop(1), Zero]);
        Check("takes *_6[_2]", types, [.. start, Borrow(6, array, true), Assign(4, new MirRvalue.Take(through)), Drop(4), End(6), Drop(1), Zero]);

        // An object leaves its slot only through a reference to the slot, and then null takes its place.
        var slot = new Place(new LocalId(7));
        MirType[] slots = [.. types, MirType.Reference(Maybe, isExclusive: true)];
        Check(null, slots, [.. start, Borrow(7, element, true), Assign(4, new MirRvalue.Take(slot.Referent())), End(7), Drop(4), Drop(1), Zero]);
        Check("takes *_7 of type Nullable", [.. types, MirType.Reference(Maybe, isExclusive: false)], [.. start, Borrow(7, element, false), Assign(4, new MirRvalue.Take(slot.Referent())), End(7), Drop(4), Drop(1), Zero]);
    }

    [Fact]
    public void Checks_texts_and_output()
    {
        var index = new LocalId(2);
        var character = new Place(new LocalId(1)).Element(index);
        MirStatement[] start = [Set(1, new MirOperand.ConstString("ab")), Set(2, MirOperand.ConstInt32(1))];
        MirType[] types = [MirType.String, MirType.Int32, MirType.Reference(MirType.Char, isExclusive: false)];
        Check(null, types, [.. start, new MirStatement.Check(character), new MirStatement.Write(new MirOperand.Copy(character)), Drop(1), Zero]);
        Check(null, types, [.. start, Assign(0, new MirRvalue.LengthOf(new Place(new LocalId(1)))), Drop(1)]);
        Check("which is read-only", types, [.. start, Assign(character, new MirRvalue.Use(new MirOperand.ConstInteger(MirType.Char, 1))), Zero]);
        Check("_1[_2] cannot be borrowed", types, [.. start, Borrow(3, character, false), End(3), Zero]);
        Check("length of _2 of type Int32", types, [.. start, Assign(0, new MirRvalue.LengthOf(new Place(index)))]);
        Check("read of _1, which is not live", types, [start[1], new MirStatement.Write(new MirOperand.Copy(new Place(new LocalId(1)))), Zero]);
        Check("check of _1, which is not live", types, [start[1], new MirStatement.Check(character), Zero]);
        Check("_2 may be read before initialization", types, [start[0], new MirStatement.Check(character), Zero]);
        Check("writes a value of type Double", [], new MirStatement.Write(new MirOperand.ConstFloating(MirType.Double, 1)), Zero);
        Check("writes a value of type Byte", [], new MirStatement.Write(new MirOperand.ConstInteger(MirType.Byte, 1)), Zero);
        Check("check of _1, which is not live", [MirType.Int32Array, MirType.Int32], start[1], new MirStatement.Check(character), Zero);
    }

    /// <summary>Each share of a string is released or passed on exactly once, so the count is right (ADR-0027).</summary>
    [Fact]
    public void Checks_the_shares_of_strings()
    {
        var text = new MirOperand.ConstString("ab");
        var first = new Place(new LocalId(1));
        MirType[] types = [MirType.String, MirType.String, MirType.Bool, MirType.Reference(MirType.String, isExclusive: true), Box];
        MirStatement start = Set(1, text);
        MirRvalue share = new MirRvalue.Share(first);
        Check(null, types, start, Assign(2, share), Drop(1), Drop(2), Zero);
        Check(null, types, start, Assign(2, share), Drop(2), Drop(1), Zero);
        Check(null, types, start, Set(2, Move(1)), Drop(2), Zero);
        Check(null, types, start, new MirStatement.Write(new MirOperand.Copy(first)), Drop(1), Zero);

        // One share for each release, and none for a copy.
        Check("returns without ending [_1]", types, start, Zero);
        Check("returns without ending [_2]", types, start, Assign(2, share), Drop(1), Zero);
        Check("drop of _1, which is not live", types, start, Drop(1), Drop(1), Zero);
        Check("drop of _1, which is not live", types, start, Set(2, Move(1)), Drop(1), Drop(2), Zero);
        Check("share of _1, which is not live", types, Assign(2, share), Drop(2), Zero);
        Check("assignment to live owner _1", types, start, Set(1, text), Drop(1), Zero);
        Check("copies _1 of type String", types, start, Set(2, new MirOperand.Copy(first)), Drop(1), Drop(2), Zero);
        Check("moves the string _1 into an operation that only reads it", types, start, new MirStatement.Write(Move(1)), Zero);
        Check(
            "moves the string _1 into an operation that only reads it",
            types,
            start, Assign(3, new MirRvalue.Binary(MirBinaryOperator.Equal, Move(1), text)), Zero);

        // The place of a string can be borrowed like every other one, but it never keeps an object in its place.
        Check("share of _1 during an exclusive loan", types, start, Borrow(4, first, true), Assign(2, share), End(4), Drop(1), Drop(2), Zero);
        Check(null, types, start, Borrow(4, first, true), new MirStatement.Replace(new Place(new LocalId(4)).Referent(), text), End(4), Drop(1), Zero);
        Check("overwrites *_4 of type String", types, start, Borrow(4, first, true), Set(new Place(new LocalId(4)).Referent(), text), End(4), Drop(1), Zero);
        Check("holds _1 of type String", [.. types, MirType.Hold], start, Assign(6, new MirRvalue.Hold(first)), End(6), Drop(1), Zero);
        Check("_1 cannot be borrowed", types, start, Assign(4, new MirRvalue.Borrow(first, IsExclusive: true, IsLent: true)), End(4), Drop(1), Zero);
        Check("shares _5 of type Owner", types, Assign(2, new MirRvalue.Share(new Place(new LocalId(5)))), Drop(2), Zero);

        // A field of an object owns a share as well.
        MirType[] boxes = [Box, MirType.String];
        var name = PartOf(1, 1);
        Check(null, boxes, Assign(1, new MirRvalue.Construct(new ClassId(0), [.. BoxFields])), Assign(2, new MirRvalue.Share(name)), new MirStatement.Replace(name, Move(2)), Drop(1), Zero);
        Check("overwrites _1.1 of type String", boxes, Assign(1, new MirRvalue.Construct(new ClassId(0), [.. BoxFields])), Set(name, text), Drop(1), Zero);
    }

    [Fact]
    public void Checks_new_strings()
    {
        var one = MirOperand.ConstInt32(1);
        var text = new Place(new LocalId(1));
        var letters = new Place(new LocalId(2));
        var number = new Place(new LocalId(3));
        MirType[] types = [MirType.String, MirType.Array(MirType.Char), MirType.Int32, MirType.String, MirType.Int32Array, MirType.Nullable(MirType.Array(MirType.Char))];
        MirStatement[] start = [Set(1, new MirOperand.ConstString("ab")), Assign(2, new MirRvalue.AllocateArray(MirType.Char, one)), Set(3, one)];
        MirStatement[] end = [Drop(1), Drop(2), Zero];
        Join(null, new MirPiece.Value(new MirOperand.Copy(text)), new MirPiece.Value(new MirOperand.LineEnd()), new MirPiece.Value(new MirOperand.Copy(number)));
        Join(null, new MirPiece.Slice(text, one, new MirOperand.Copy(number)), new MirPiece.Slice(letters, one, one), new MirPiece.Elements(letters));
        Join("joins nothing");
        Join("joins a value of type Double", new MirPiece.Value(new MirOperand.ConstFloating(MirType.Double, 1)));
        Join("joins a value of type Byte", new MirPiece.Value(new MirOperand.ConstInteger(MirType.Byte, 1)));
        Join("moves the string _1 into an operation that only reads it", new MirPiece.Value(Move(1)));
        Join("joins the elements of _1 of type String", new MirPiece.Elements(text));
        Join("joins the elements of _3 of type Int32", new MirPiece.Elements(number));
        Join("joins a slice of _3 of type Int32", new MirPiece.Slice(number, one, one));
        Join("start of a slice expected Int32 but found Bool", new MirPiece.Slice(text, new MirOperand.ConstBool(true), one));
        Join("length of a slice expected Int32 but found String", new MirPiece.Slice(text, one, new MirOperand.Copy(text)));
        Join("read of _4, which is not live", new MirPiece.Value(new MirOperand.Copy(new Place(new LocalId(4)))));

        // An array that can be null has no slice, but all of its elements can be none.
        var maybe = new Place(new LocalId(6));
        MirStatement none = Set(6, new MirOperand.ConstNull(types[5]));
        Check(null, types, [.. start, none, Assign(4, new MirRvalue.Join([new MirPiece.Elements(maybe)])), Drop(4), Drop(6), .. end]);
        Check("joins a slice of _6 of type Nullable", types, [.. start, none, Assign(4, new MirRvalue.Join([new MirPiece.Slice(maybe, one, one)])), Drop(4), Drop(6), .. end]);
        Check("joins the elements of _5 of type Array(Int32)", types, [.. start, Assign(5, new MirRvalue.AllocateArray(MirType.Int32, one)), Assign(4, new MirRvalue.Join([new MirPiece.Elements(new Place(new LocalId(5)))])), Drop(4), Drop(5), .. end]);

        // A new string has one share, which something must release.
        var joined = new MirRvalue.Join([new MirPiece.Value(one)]);
        Check("returns without ending [_4]", types, [.. start, Assign(4, joined), .. end]);
        Check("assignment expected Int32 but found String", types, [.. start, Assign(3, joined), .. end]);

        var letter = new MirOperand.ConstInteger(MirType.Char, 'a');
        Check(null, types, [.. start, Assign(4, new MirRvalue.Repeat(letter, one)), Drop(4), .. end]);
        Check("repeated value expected Char but found Int32", types, [.. start, Assign(4, new MirRvalue.Repeat(one, one)), Drop(4), .. end]);
        Check("number of characters expected Int32 but found Char", types, [.. start, Assign(4, new MirRvalue.Repeat(letter, letter)), Drop(4), .. end]);
        Check("writes nothing", types, [.. start, new MirStatement.Write(), .. end]);
        Check("writes a value of type Byte", types, [.. start, new MirStatement.Write(one, new MirOperand.ConstInteger(MirType.Byte, 1)), .. end]);

        void Join(string? error, params MirPiece[] pieces) => Check(error, types, [.. start, Assign(4, new MirRvalue.Join([.. pieces])), Drop(4), .. end]);
    }

    [Fact]
    public void Checks_strings_that_can_be_null()
    {
        var one = MirOperand.ConstInt32(1);
        var nullable = MirType.Nullable(MirType.String);
        var text = new Place(new LocalId(1));
        var maybe = new Place(new LocalId(2));
        MirType[] types = [MirType.String, nullable, nullable, MirType.String, MirType.Bool, MirType.Int32];
        MirStatement[] start = [Set(1, new MirOperand.ConstString("a")), Set(2, new MirOperand.ConstNull(nullable))];
        MirStatement[] end = [Drop(1), Drop(2), Zero];
        Accept(Assign(3, new MirRvalue.Share(maybe)), Drop(3));
        Accept(Assign(5, new MirRvalue.IsNull(maybe)));
        Accept(Assign(5, new MirRvalue.Binary(MirBinaryOperator.Equal, new MirOperand.Copy(text), new MirOperand.Copy(maybe))));
        Accept(Assign(4, new MirRvalue.Join([new MirPiece.Value(new MirOperand.Copy(maybe))])), Drop(4));
        Accept(Assign(6, new MirRvalue.LengthOf(maybe.NonNull())));
        Accept(Assign(4, new MirRvalue.Share(text)), Assign(3, new MirRvalue.Wrap(new LocalId(4))), Assign(4, new MirRvalue.Unwrap(new LocalId(3))), Drop(4));
        Accept(new MirStatement.Write(new MirOperand.Copy(maybe)));
        Reject("length of _2 of type Nullable(String)", Assign(6, new MirRvalue.LengthOf(maybe)));
        Reject("joins a slice of _2 of type Nullable(String)", Assign(4, new MirRvalue.Join([new MirPiece.Slice(maybe, one, one)])), Drop(4));
        Reject("assignment expected String but found Nullable(String)", Assign(4, new MirRvalue.Share(maybe)), Drop(4));
        Reject("assignment expected Nullable(String) but found String", Assign(3, new MirRvalue.Share(text)), Drop(3));
        Reject("compares _1 of type String with null", Assign(5, new MirRvalue.IsNull(text)));
        Reject("copies _2 of type Nullable(String)", Set(3, new MirOperand.Copy(maybe)), Drop(3));
        Reject("returns without ending [_3]", Assign(3, new MirRvalue.Share(maybe)));
        Reject("holds _2 of type Nullable(String)", Assign(3, new MirRvalue.Share(maybe)), Drop(3), new MirStatement.Assign(new Place(new LocalId(7)), new MirRvalue.Hold(maybe)));

        void Accept(params MirStatement[] middle) => Check(null, types, [.. start, .. middle, .. end]);
        void Reject(string error, params MirStatement[] middle) => Check(error, [.. types, MirType.Hold], [.. start, .. middle, .. end]);
    }

    [Fact]
    public void Checks_arrays_of_strings()
    {
        var strings = MirType.Array(MirType.String);
        var nullable = MirType.Nullable(MirType.String);
        var maybes = MirType.Array(nullable);
        MirType[] types = [MirType.String, strings, maybes, nullable, MirType.Int32, MirType.String];
        MirStatement[] start = [Set(1, new MirOperand.ConstString("a")), Set(5, MirOperand.ConstInt32(0))];
        var element = new Place(new LocalId(2)).Element(new LocalId(5));
        var created = Assign(2, new MirRvalue.NewArray(MirType.String, [Move(1), new MirOperand.ConstString("b")]));
        Accept(created, Drop(2));
        Accept(Assign(2, new MirRvalue.NewArray(MirType.String, [])), Drop(1), Drop(2));
        Accept(Assign(3, new MirRvalue.AllocateArray(nullable, MirOperand.ConstInt32(3))), Drop(1), Drop(3));
        Accept(created, Assign(6, new MirRvalue.Share(element)), new MirStatement.Replace(element, Move(6)), Drop(2));
        Reject("allocates an array of String", Assign(2, new MirRvalue.AllocateArray(MirType.String, MirOperand.ConstInt32(3))), Drop(1), Drop(2));
        Reject("copies _1 of type String", Assign(2, new MirRvalue.NewArray(MirType.String, [new MirOperand.Copy(new Place(new LocalId(1)))])), Drop(1), Drop(2));
        Reject("move from _1, which is not live", Assign(2, new MirRvalue.NewArray(MirType.String, [Move(1), Move(1)])), Drop(2));
        Reject("element expected String but found Nullable(String)", Assign(2, new MirRvalue.NewArray(MirType.String, [new MirOperand.ConstNull(nullable)])), Drop(1), Drop(2));
        Reject("assignment expected Array(Nullable(String)) but found Array(String)", Assign(3, new MirRvalue.NewArray(MirType.String, [Move(1)])), Drop(3));
        Reject("creates an array of Void", Assign(2, new MirRvalue.NewArray(MirType.Void, [])), Drop(1), Drop(2));
        Reject("copies _2[_5] of type String", created, Set(6, new MirOperand.Copy(element)), Drop(6), Drop(2));
        Reject("overwrites _2[_5] of type String", created, Set(element, new MirOperand.ConstString("c")), Drop(2));
        Reject("returns without ending [_2]", created);

        void Accept(params MirStatement[] middle) => Check(null, types, [.. start, .. middle, Zero]);
        void Reject(string error, params MirStatement[] middle) => Check(error, types, [.. start, .. middle, Zero]);
    }

    [Fact]
    public void Checks_structs_with_strings()
    {
        var tag = MirType.Struct(new ClassId(4));
        var outer = MirType.Struct(new ClassId(5));
        MirType[] types = [outer, tag, tag, MirType.Array(tag), MirType.Int32, outer];
        MirStatement[] start = [Set(1, MirOperand.DefaultOf(outer)), Set(5, MirOperand.ConstInt32(0))];
        var inner = PartOf(1, 1);
        var element = new Place(new LocalId(4)).Element(new LocalId(5));
        var construct = new MirRvalue.Construct(new ClassId(5), [MirOperand.ConstInt32(1), Move(2)]);
        Accept(Assign(2, new MirRvalue.Share(inner)), new MirStatement.Replace(inner, Move(2)), Drop(1));
        Accept(Assign(2, new MirRvalue.Share(inner)), Assign(6, construct), Drop(6), Drop(1));
        Accept(Assign(4, new MirRvalue.AllocateArray(tag, MirOperand.ConstInt32(1))), Assign(2, new MirRvalue.Share(element)), new MirStatement.Replace(element, Move(2)), Drop(4), Drop(1));

        // Each of these would count a string wrongly, although nothing in the type says that it has one.
        Reject("copies _1 of type Struct(5)", Set(6, new MirOperand.Copy(new Place(new LocalId(1)))), Drop(6), Drop(1));
        Reject("copies _1.1 of type Struct(4)", Set(2, new MirOperand.Copy(inner)), Drop(2), Drop(1));
        Reject("overwrites _1.1 of type Struct(4)", Set(inner, MirOperand.DefaultOf(tag)), Drop(1));
        Reject("replaces _1.0 of type Int32", new MirStatement.Replace(PartOf(1, 0), MirOperand.ConstInt32(1)), Drop(1));
        Reject("returns without ending [_1]");
        Reject("assignment to live owner _1", Set(1, MirOperand.DefaultOf(outer)), Drop(1));
        Reject("drop of _2, which is not live", Assign(2, new MirRvalue.Share(inner)), Assign(6, construct), Drop(2), Drop(6), Drop(1));
        Reject("shares _1.0 of type Int32", Assign(5, new MirRvalue.Share(PartOf(1, 0))), Drop(1));

        void Accept(params MirStatement[] middle) => Check(null, types, [.. start, .. middle, Zero]);
        void Reject(string error, params MirStatement[] middle) => Check(error, types, [.. start, .. middle, Zero]);
    }

    [Fact]
    public void Checks_owners_that_can_be_null()
    {
        var next = PartOf(1, 1);
        var nothing = new MirOperand.ConstNull(Maybe);
        MirType[] types = [Node, Maybe, Node, MirType.Bool];
        Check(null, types, NewNode(1), Assign(2, new MirRvalue.Take(next)), Assign(3, new MirRvalue.Unwrap(new LocalId(2))), Drop(3), Drop(1), Zero);
        Check(null, types, NewNode(1), NewNode(3), Assign(2, new MirRvalue.Wrap(new LocalId(3))), new MirStatement.Replace(next, Move(2)), Drop(1), Zero);
        Check(null, types, NewNode(1), new MirStatement.Replace(next, nothing), Assign(4, new MirRvalue.IsNull(next)), Drop(1), Zero);
        Check(null, types, NewNode(1), Set(0, new MirOperand.Copy(next.NonNull().Field(new FieldId(0)))), Drop(1));

        // Only a step or an operation that checks for null leads to the object.
        Check("_1.1.0 does not exist", types, NewNode(1), Set(0, new MirOperand.Copy(next.Field(new FieldId(0)))), Drop(1));
        Check("_1!.0 does not exist", types, NewNode(1), Set(0, new MirOperand.Copy(new Place(new LocalId(1)).NonNull().Field(new FieldId(0)))), Drop(1));
        Check("assignment expected Owner(3) but found Nullable", types, NewNode(1), Assign(2, new MirRvalue.Take(next)), Set(3, Move(2)), Drop(3), Drop(1), Zero);
        Check("unknown operand", types, Set(3, new MirOperand.ConstNull(Node)), Drop(3), Zero);
        Check("_2 is not an owner with an object, or a string", types, Set(2, nothing), Assign(2, new MirRvalue.Wrap(new LocalId(2))), Drop(2), Zero);
        Check("_1 is not an owner or a string that can be null", types, NewNode(1), Assign(3, new MirRvalue.Unwrap(new LocalId(1))), Drop(3), Zero);
        Check("compares _1 of type Owner(3) with null", types, NewNode(1), Assign(4, new MirRvalue.IsNull(new Place(new LocalId(1)))), Drop(1), Zero);
        Check("overwrites _1.1 of type Nullable", types, NewNode(1), Set(next, nothing), Drop(1), Zero);

        // Only a place that can be null can lose its owner, and only if nothing refers to it.
        Check("takes _1.0 of type Owner", [Pair, Box], [.. NewPair(1, 2), Assign(2, new MirRvalue.Take(PartOf(1, 0))), Drop(2), Drop(1), Zero]);
        Check("takes _2 of type Nullable", [Node, Maybe, Maybe], Set(2, nothing), Assign(3, new MirRvalue.Take(new Place(new LocalId(2)))), Drop(3), Drop(2), Zero);
        Check("move from _1, which is not live", types, Assign(2, new MirRvalue.Take(next)), Drop(2), Zero);
        Check("move from _2, which is not live", types, Assign(3, new MirRvalue.Unwrap(new LocalId(2))), Drop(3), Zero);
        Check("move from _3, which is not live", types, Assign(2, new MirRvalue.Wrap(new LocalId(3))), Drop(2), Zero);
        Check("assignment to live owner _2", types, NewNode(1), Set(2, nothing), Assign(2, new MirRvalue.Take(next)), Drop(2), Drop(1), Zero);
        foreach (bool isExclusive in new[] { true, false })
        {
            var reference = MirType.Reference(Node, isExclusive);
            Check(
                "move from _1.1 during a loan of _1.1!",
                [Node, Maybe, reference],
                NewNode(1), Borrow(3, next.NonNull(), isExclusive), Assign(2, new MirRvalue.Take(next)), End(3), Drop(2), Drop(1), Zero);
            Check(
                isExclusive ? null : "takes *_3.1 of type Nullable",
                [Node, Maybe, reference],
                NewNode(1), Borrow(3, new Place(new LocalId(1)), isExclusive), Assign(2, new MirRvalue.Take(ReferentPart(3, 1))), End(3), Drop(2), Drop(1), Zero);
        }

        Check("has invalid type Nullable", [MirType.Nullable(MirType.Int32)], Zero);
                Check("has invalid type Nullable", [MirType.Nullable(Maybe)], Zero);
        // A new array has null in every element, also if the elements are arrays.
        Check("has invalid type Array", [MirType.Array(MirType.Array(MirType.Int32))], Zero);
        Check("has invalid type Array", [MirType.Array(MirType.Nullable(MirType.Array(Node)))], Zero);
        Check(null, [MirType.Array(MirType.Nullable(MirType.Array(MirType.Int32)))], Zero);
        Check(null, [MirType.Array(MirType.Nullable(MirType.Array(MirType.Nullable(MirType.Array(Maybe)))))], Zero);
    }

    [Fact]
    public void Checks_references_that_move_on()
    {
        var nothing = new MirOperand.ConstNull(Maybe);
        var one = new Place(new LocalId(1));
        var step = new Place(new LocalId(2)).Referent().NonNull().Field(new FieldId(1));
        MirStatement rebind = new MirStatement.Rebind(new LocalId(2), step);
        foreach (bool isExclusive in new[] { true, false })
        {
            var reference = MirType.Reference(Maybe, isExclusive);
            Check(null, [Maybe, reference], Set(1, nothing), Borrow(2, one, isExclusive), rebind, rebind, End(2), Drop(1), Zero);
            Check("_2 cannot refer to _1!.1", [Maybe, reference], Set(1, nothing), Borrow(2, one, isExclusive), new MirStatement.Rebind(new LocalId(2), one.NonNull().Field(new FieldId(1))), End(2), Drop(1), Zero);
            Check("_2 cannot refer to *_2!", [Maybe, reference], Set(1, nothing), Borrow(2, one, isExclusive), new MirStatement.Rebind(new LocalId(2), new Place(new LocalId(2)).Referent().NonNull()), End(2), Drop(1), Zero);
            Check("borrow of _2, which is not live", [Maybe, reference], Set(1, nothing), rebind, Drop(1), Zero);
            Check("_3 cannot refer to *_2!.1", [Maybe, reference, reference], Set(1, nothing), Borrow(2, one, isExclusive), new MirStatement.Rebind(new LocalId(3), step), End(2), Drop(1), Zero);

            // The loan stays, so the owner cannot change, however far the reference goes.
            Check("drop of _1 during a loan of _1", [Maybe, reference], Set(1, nothing), Borrow(2, one, isExclusive), rebind, Drop(1), End(2), Zero);

            // Another reference to what the first one leaves behind, or goes to.
            Check(
                isExclusive ? "loan of *_2!.1 conflicts with the one of *_2!.1" : null,
                [Maybe, reference, MirType.Reference(Maybe, isExclusive: false)],
                Set(1, nothing), Borrow(2, one, isExclusive), Borrow(3, step, false), rebind, End(3), End(2), Drop(1), Zero);
        }

        // An owner that cannot be null can be read as one that can, but not replaced.
        Check(null, [Node, MirType.Reference(Maybe, false)], NewNode(1), Assign(2, new MirRvalue.Borrow(one, IsExclusive: false, IsWidened: true)), End(2), Drop(1), Zero);
        Check("_1 cannot be borrowed", [Node, MirType.Reference(Maybe, true)], NewNode(1), Assign(2, new MirRvalue.Borrow(one, IsExclusive: true, IsWidened: true)), End(2), Drop(1), Zero);
        Check("_1 cannot be borrowed", [Maybe, MirType.Reference(Maybe, false)], Set(1, nothing), Assign(2, new MirRvalue.Borrow(one, IsExclusive: false, IsWidened: true)), End(2), Drop(1), Zero);
    }

    [Fact]
    public void Checks_owners_that_must_stay_in_their_place()
    {
        var next = PartOf(1, 1);
        var deeper = next.NonNull().Field(new FieldId(1));
        var exclusive = MirType.Reference(Maybe, isExclusive: true);
        MirStatement clear = new MirStatement.Replace(next, new MirOperand.ConstNull(Maybe));
        MirStatement[] start = [NewNode(1), Assign(3, new MirRvalue.Hold(next))];
        MirType[] types = [Node, Maybe, MirType.Hold, exclusive];

        // What is in the object can change, and the owner can be read.
        Check(null, types, [.. start, new MirStatement.Replace(deeper, new MirOperand.ConstNull(Maybe)), End(3), clear, Drop(1), Zero]);
        Check(null, types, [.. start, Assign(2, new MirRvalue.Take(deeper)), Borrow(4, deeper, true), End(4), End(3), Drop(2), Drop(1), Zero]);
        Check(null, types, [.. start, Set(PartOf(1, 0), MirOperand.ConstInt32(2)), Borrow(4, next.NonNull().Field(new FieldId(1)), true), End(4), End(3), Drop(1), Zero]);

        // The owner must not go away, and neither must anything that contains it.
        Check("write to _1.1 during a hold of _1.1", types, [.. start, clear, End(3), Drop(1), Zero]);
        Check("move from _1.1 during a hold of _1.1", types, [.. start, Assign(2, new MirRvalue.Take(next)), End(3), Drop(2), Drop(1), Zero]);
        Check("exclusive borrow of _1.1 during a hold of _1.1", types, [.. start, Borrow(4, next, true), End(4), End(3), Drop(1), Zero]);
        Check("drop of _1 during a hold of _1.1", types, [.. start, Drop(1), End(3), Zero]);
        Check("move from _1 during a hold of _1.1", types, [.. start, Assign(2, new MirRvalue.Wrap(new LocalId(1))), End(3), Drop(2), Zero]);
        Check("hold of _1.1 conflicts with the loan of _1.1", types, NewNode(1), Borrow(4, next, true), start[1], End(3), End(4), Drop(1), Zero);
        Check("hold of _1, which is not live", types, start[1], End(3), Zero);

        Check("holds _1.0 of type Int32", types, NewNode(1), Assign(3, new MirRvalue.Hold(PartOf(1, 0))), End(3), Drop(1), Zero);
        Check("holds _1.1! of type Owner(3)", types, NewNode(1), Assign(3, new MirRvalue.Hold(next.NonNull())), End(3), Drop(1), Zero);
        Check("_3 is not an owner", types, [.. start, Set(2, Move(3)), Drop(1), Zero]);
    }

    [Fact]
    public void Rejects_arrays_and_variables_of_invalid_types()
    {
        Check(null, [MirType.Array(Point)], Assign(1, new MirRvalue.AllocateArray(Point, MirOperand.ConstInt32(1))), Drop(1), Zero);
        foreach (var element in new[] { Box, MirType.Int32Array, MirType.Void })
        {
            Check("has invalid type Array", [MirType.Array(element)], Zero);
            Check($"allocates an array of {element}", [MirType.Int32Array], Assign(1, new MirRvalue.AllocateArray(element, MirOperand.ConstInt32(1))), Drop(1), Zero);
        }

        Check("has invalid type Struct(0)", [MirType.Struct(new ClassId(0))], Zero);
        Check("has invalid type Owner(2)", [MirType.Owner(new ClassId(2))], Zero);
        Check("has invalid type Struct(9)", [MirType.Struct(new ClassId(9))], Zero);
        Check("has invalid type Void", [MirType.Void], Zero);
        Check("has invalid type", [MirType.Reference(MirType.Reference(MirType.Int32, true), true)], Zero);
    }

    private static Place PartOf(int local, int field) => new Place(new LocalId(local)).Field(new FieldId(field));

    private static MirOperand Move(int local) => new MirOperand.Move(new LocalId(local));

    private static MirStatement Assign(Place place, MirRvalue value) => new MirStatement.Assign(place, value);

    private static MirStatement Assign(int local, MirRvalue value) => Assign(new Place(new LocalId(local)), value);

    private static MirStatement Set(Place place, MirOperand value) => Assign(place, new MirRvalue.Use(value));

    private static MirStatement Set(int local, MirOperand value) => Assign(local, new MirRvalue.Use(value));

    private static MirStatement Borrow(int reference, Place place, bool isExclusive) => Assign(reference, new MirRvalue.Borrow(place, isExclusive));

    private static MirStatement Lend(int reference, Place place, bool isWidened = false) =>
        Assign(reference, new MirRvalue.Borrow(place, IsExclusive: true, isWidened, IsLent: true));

    private static MirStatement End(int reference) => new MirStatement.StorageDead(new LocalId(reference));

    private static MirStatement Drop(int owner) => new MirStatement.Drop(new LocalId(owner));

    private static Place ReferentPart(int reference, int field) => new Place(new LocalId(reference)).Referent().Field(new FieldId(field));

    /// <summary>A node without a successor.</summary>
    private static MirStatement NewNode(int local) =>
        Assign(local, new MirRvalue.Construct(new ClassId(3), [MirOperand.ConstInt32(1), new MirOperand.ConstNull(Maybe)]));

    private static MirStatement NewBox(int local) => Assign(local, new MirRvalue.Construct(new ClassId(0), [.. BoxFields]));

    /// <summary>Two new boxes, the second one in a spare local, and the pair that owns them.</summary>
    private static MirStatement[] NewPair(int local, int box) =>
        [NewBox(box), NewBox(Spare), Assign(local, new MirRvalue.Construct(new ClassId(1), [Move(box), Move(Spare)]))];

    private static readonly MirType Exclusive = MirType.Reference(MirType.Int32, isExclusive: true);

    /// <summary>
    /// <c>static ref int First(ref int a, scoped ref int b)</c> with two more locals: an int <c>_3</c> and a reference
    /// <c>_4</c>.
    /// </summary>
    private static MirMethod FirstMethod(MirStatement[] statements) => new(
        new MethodId(1),
        "Program.First(ref i32,ref i32)",
        Exclusive,
        ParameterCount: 2,
        [
            new MirLocal(LocalId.Return, Exclusive, MirLocalKind.Return, null),
            new MirLocal(new LocalId(1), Exclusive, MirLocalKind.Parameter, "a"),
            new MirLocal(new LocalId(2), Exclusive, MirLocalKind.Parameter, "b", IsScoped: true),
            new MirLocal(new LocalId(3), MirType.Int32, MirLocalKind.User, "v"),
            new MirLocal(new LocalId(4), Exclusive, MirLocalKind.User, "w"),
        ],
        [new MirBlock([.. statements], new MirTerminator.Return())]);

    /// <summary>
    /// Main with ints <c>_1</c> and <c>_2</c> and references <c>_3</c> to <c>_5</c>: the given statements, then
    /// <c>_5 = First(move _3, move _4)</c>, then the statements after the call and a return.
    /// </summary>
    private static MirProgram ReturnedProgram(MirStatement[] first, MirStatement[] call, MirStatement[] after) => new(
        [.. Classes],
        [
            new MirMethod(
                new MethodId(0),
                "Program.Main()",
                MirType.Int32,
                ParameterCount: 0,
                [
                    new MirLocal(LocalId.Return, MirType.Int32, MirLocalKind.Return, null),
                    new MirLocal(new LocalId(1), MirType.Int32, MirLocalKind.User, "n"),
                    new MirLocal(new LocalId(2), MirType.Int32, MirLocalKind.User, "r"),
                    new MirLocal(new LocalId(3), Exclusive, MirLocalKind.Temporary, null),
                    new MirLocal(new LocalId(4), Exclusive, MirLocalKind.Temporary, null),
                    new MirLocal(new LocalId(5), Exclusive, MirLocalKind.User, "x"),
                ],
                [
                    new MirBlock(
                        [.. call],
                        new MirTerminator.Call(new MethodId(1), [Move(3), Move(4)], new Place(new LocalId(5)), new BlockId(1), null)),
                    new MirBlock([.. after, Zero], new MirTerminator.Return()),
                ]),
            FirstMethod(first),
        ],
        new MethodId(0));

    private static readonly MirStatement[] StandardCall =
        [Set(1, MirOperand.ConstInt32(1)), Set(2, MirOperand.ConstInt32(2)), Borrow(3, new Place(new LocalId(1)), true), Borrow(4, new Place(new LocalId(2)), true)];

    private static void CheckReturned(string? error, MirStatement[] first) =>
        Expect(error, ReturnedProgram(first, StandardCall, [End(5)]));

    private static void CheckCaller(string? error, MirStatement[] call, MirStatement[] after) =>
        Expect(error, ReturnedProgram([Borrow(0, new Place(new LocalId(1)).Referent(), true), End(2), End(1)], call, after));

    private static readonly MirType LentNode = MirType.Reference(Node, isExclusive: true, isLent: true);
    private static readonly MirType PlaceOfNode = MirType.Reference(Node, isExclusive: true);

    /// <param name="statements">Of <c>Node.Change</c>, see <see cref="CallProgram"/>.</param>
    private static void CheckMethod(string? error, MirStatement[] statements, int? callee = null, int argument = 0) =>
        Expect(error, CallProgram(LentNode, LentNode, new MirRvalue.Borrow(new Place(new LocalId(2)).Referent(), IsExclusive: true, IsLent: true), statements, callee, argument));

    private static void CheckCall(string? error, MirType self, MirType argument, MirRvalue borrow) =>
        Expect(error, CallProgram(self, argument, borrow, [], null, 0));

    /// <summary>
    /// Main lends the node in <c>_1</c> to <c>_2</c>, calls <c>Node.Change</c> with <c>_3</c>, and changes a part of the node
    /// through <c>_2</c>. <c>Node.Change</c> has locals of every type that can lead to its object. <c>Program.Fill</c>
    /// replaces the node in the place that it gets.
    /// </summary>
    /// <param name="self">The type of <c>this</c> in <c>Node.Change</c>.</param>
    /// <param name="callee">The method that <c>Node.Change</c> calls at its end, if any, with <paramref name="passed"/>.</param>
    private static MirProgram CallProgram(MirType self, MirType argument, MirRvalue borrow, MirStatement[] statements, int? callee, int passed)
    {
        MirLocal Local(int index, MirType type) => new(new LocalId(index), type, MirLocalKind.User, $"v{index}");
        MirMethod Method(int id, string name, MirType returned, MirType[] parameters, MirType[] locals, params MirBlock[] blocks) => new(
            new MethodId(id),
            name,
            returned,
            parameters.Length,
            [
                new MirLocal(LocalId.Return, returned, MirLocalKind.Return, null),
                .. parameters.Select((type, i) => new MirLocal(new LocalId(i + 1), type, MirLocalKind.Parameter, $"p{i + 1}")),
                .. locals.Select((type, i) => Local(parameters.Length + i + 1, type)),
            ],
            [.. blocks]);

        // A reference that is passed on ends with the call.
        MirStatement[] end = callee is not null && passed == 1 ? [] : [End(1)];
        MirBlock[] change = callee is { } next
            ? [
                new MirBlock([.. statements], new MirTerminator.Call(new MethodId(next), [Move(passed)], null, new BlockId(1), null)),
                new MirBlock([.. end], new MirTerminator.Return()),
            ]
            : [new MirBlock([.. statements, .. end], new MirTerminator.Return())];
        return new MirProgram(
            [.. Classes],
            [
                Method(0, "Program.Main()", MirType.Int32, [], [Node, LentNode, argument],
                    new MirBlock(
                        [NewNode(1), Lend(2, new Place(new LocalId(1))), Assign(3, borrow)],
                        new MirTerminator.Call(new MethodId(1), [Move(3)], null, new BlockId(1), null)),
                    new MirBlock([Set(ReferentPart(2, 0), MirOperand.ConstInt32(5)), End(2), Drop(1), Zero], new MirTerminator.Return())),
                Method(1, "Node.Change()", MirType.Void, [self],
                    [Node, MirType.Reference(Maybe, true, isLent: true), PlaceOfNode, MirType.Reference(Maybe, true), Maybe, LentNode, MirType.Reference(Node, false)],
                    change),
                Method(2, "Program.Fill(ref Own<Node>)", MirType.Void, [PlaceOfNode], [Node],
                    new MirBlock([NewNode(2), new MirStatement.Replace(new Place(new LocalId(1)).Referent(), Move(2)), End(1)], new MirTerminator.Return())),
            ],
            new MethodId(0));
    }

    /// <summary>A review of 2026-12-27 found that such a buffer ended the verifier with an exception.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void A_transfer_needs_a_buffer_that_exists(bool isElement)
    {
        var buffer = new Place(new LocalId(99));
        Check("unknown local _99", [MirType.Int32], Assign(1, new MirRvalue.Transfer(
            MirOperand.ConstInt32(0),
            isElement ? new Place(new LocalId(99), [new MirProjection.Index(new LocalId(1))]) : buffer.Referent(),
            MirOperand.ConstInt32(0),
            MirOperand.ConstInt32(0),
            IsWrite: false)));
    }

    private static void Expect(string? error, MirProgram program)
    {
        bool isValid = MirVerifier.TryVerify(program, out _, out var errors);
        if (error is null)
        {
            Assert.True(isValid, string.Join('\n', errors));
        }
        else
        {
            Assert.False(isValid);
            Assert.True(errors.Any(e => e.Contains(error, StringComparison.Ordinal)), $"expected '{error}' but found\n{string.Join('\n', errors)}");
        }
    }

    /// <param name="error">Part of the expected error, or null if the program is valid.</param>
    /// <param name="types">Of the locals after the return value, which is an int.</param>
    private static void Check(string? error, MirType[] types, params MirStatement[] statements)
    {
        MirType[] all = [.. types, .. Enumerable.Repeat(Box, Math.Max(0, Spare - types.Length))];
        var program = new MirProgram(
            [.. Classes],
            [
                new MirMethod(
                    new MethodId(0),
                    "Program.Main()",
                    MirType.Int32,
                    ParameterCount: 0,
                    [
                        new MirLocal(LocalId.Return, MirType.Int32, MirLocalKind.Return, null),
                        .. all.Select((type, i) => new MirLocal(new LocalId(i + 1), type, MirLocalKind.User, $"v{i + 1}")),
                    ],
                    [new MirBlock([.. statements], new MirTerminator.Return())]),
            ],
            new MethodId(0));

        bool isValid = MirVerifier.TryVerify(program, out _, out var errors);
        if (error is null)
        {
            Assert.True(isValid, string.Join('\n', errors));
        }
        else
        {
            Assert.False(isValid);
            Assert.True(errors.Any(e => e.Contains(error, StringComparison.Ordinal)), $"expected '{error}' but found\n{string.Join('\n', errors)}");
        }
    }
}

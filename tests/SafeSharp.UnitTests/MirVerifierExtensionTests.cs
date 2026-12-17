using SafeSharp.IR;

namespace SafeSharp.UnitTests;

/// <summary>Hand-built MIR with numbers, texts, structs, owners in fields and references to references.</summary>
public class MirVerifierExtensionTests
{
    private static readonly MirType Box = MirType.Owner(new ClassId(0));
    private static readonly MirType Pair = MirType.Owner(new ClassId(1));
    private static readonly MirType Point = MirType.Struct(new ClassId(2));
    private static readonly MirStatement Zero = Set(0, MirOperand.ConstInt32(0));

    private const int Spare = 5;

    private static readonly MirClass[] Classes =
    [
        new(new ClassId(0), "Box", [new MirField("Value", MirType.Int32), new MirField("Name", MirType.String)]),
        new(new ClassId(1), "Pair", [new MirField("First", Box), new MirField("Second", Box)]),
        new(new ClassId(2), "Point", [new MirField("X", MirType.Double), new MirField("Flag", MirType.Bool)], IsStruct: true),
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
        Check("write to *_2 during a loan of *_2", [MirType.Int32, reference, reference], [.. start, Assign(first, new MirRvalue.Use(MirOperand.ConstInt32(2))), End(3), End(2), Zero]);
        Check("end of _2 during a loan of *_2", [MirType.Int32, reference, reference], [.. start, End(2), End(3), Zero]);
        Check("borrow of _2, which is not live", [MirType.Int32, reference, reference], start[0], start[2], End(3), Zero);
    }

    [Fact]
    public void Checks_texts_and_output()
    {
        var index = new LocalId(2);
        var character = new Place(new LocalId(1)).Element(index);
        MirStatement[] start = [Set(1, new MirOperand.ConstString("ab")), Set(2, MirOperand.ConstInt32(1))];
        MirType[] types = [MirType.String, MirType.Int32, MirType.Reference(MirType.Char, isExclusive: false)];
        Check(null, types, [.. start, new MirStatement.CheckIndex(character), new MirStatement.Write(new MirOperand.Copy(character)), Zero]);
        Check(null, types, [.. start, Assign(0, new MirRvalue.LengthOf(new Place(new LocalId(1))))]);
        Check("which is read-only", types, [.. start, Assign(character, new MirRvalue.Use(new MirOperand.ConstInteger(MirType.Char, 1))), Zero]);
        Check("_1[_2] cannot be borrowed", types, [.. start, Borrow(3, character, false), End(3), Zero]);
        Check("length of _2 of type Int32", types, [.. start, Assign(0, new MirRvalue.LengthOf(new Place(index)))]);
        Check("_1 may be read before initialization", types, [start[1], new MirStatement.Write(new MirOperand.Copy(new Place(new LocalId(1)))), Zero]);
        Check("_1 may be read before initialization", types, [start[1], new MirStatement.CheckIndex(character), Zero]);
        Check("_2 may be read before initialization", types, [start[0], new MirStatement.CheckIndex(character), Zero]);
        Check("writes a value of type Double", [], new MirStatement.Write(new MirOperand.ConstFloating(MirType.Double, 1)), Zero);
        Check("writes a value of type Byte", [], new MirStatement.Write(new MirOperand.ConstInteger(MirType.Byte, 1)), Zero);
        Check("check of _1, which is not live", [MirType.Int32Array, MirType.Int32], start[1], new MirStatement.CheckIndex(character), Zero);
    }

    [Fact]
    public void Rejects_arrays_and_variables_of_invalid_types()
    {
        Check(null, [MirType.Array(Point)], Assign(1, new MirRvalue.AllocateArray(Point, MirOperand.ConstInt32(1))), Drop(1), Zero);
        foreach (var element in new[] { MirType.String, Box, MirType.Int32Array, MirType.Void })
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

    private static MirStatement Set(int local, MirOperand value) => Assign(local, new MirRvalue.Use(value));

    private static MirStatement Borrow(int reference, Place place, bool isExclusive) => Assign(reference, new MirRvalue.Borrow(place, isExclusive));

    private static MirStatement End(int reference) => new MirStatement.StorageDead(new LocalId(reference));

    private static MirStatement Drop(int owner) => new MirStatement.Drop(new LocalId(owner));

    private static MirStatement NewBox(int local) => Assign(local, new MirRvalue.Construct(new ClassId(0), [.. BoxFields]));

    /// <summary>Two new boxes, the second one in a spare local, and the pair that owns them.</summary>
    private static MirStatement[] NewPair(int local, int box) =>
        [NewBox(box), NewBox(Spare), Assign(local, new MirRvalue.Construct(new ClassId(1), [Move(box), Move(Spare)]))];

    /// <param name="error">Part of the expected error, or null if the program is valid.</param>
    /// <param name="types">Of the locals after the return value, which is an int.</param>
    private static void Check(string? error, MirType[] types, params MirStatement[] statements)
    {
        MirType[] all = [.. types, .. Enumerable.Repeat(Box, Spare - types.Length)];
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

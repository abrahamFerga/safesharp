using System.Collections.Immutable;
using SafeSharp.IR;

namespace SafeSharp.UnitTests;

/// <summary>Hand-built MIR that the frontend would never produce: the verifier must not trust its input.</summary>
public class MirVerifierTests
{
    private static readonly MirOperand One = MirOperand.ConstInt32(1);
    private static readonly MirOperand True = new MirOperand.ConstBool(true);
    private static readonly Place Result = new(LocalId.Return);
    private static readonly MirTerminator Return = new MirTerminator.Return();

    [Fact]
    public void Accepts_a_minimal_program()
    {
        var program = Program(Block(Return, Set(Result, One)));

        Assert.True(MirVerifier.TryVerify(program, out var verified, out var errors), string.Join('\n', errors));
        Assert.Same(program, verified!.Program);
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(1)]
    public void Rejects_an_invalid_block_target(int target) =>
        AssertRejected("invalid branch target", Program(Block(new MirTerminator.Goto(new BlockId(target)))));

    [Fact]
    public void Rejects_a_missing_terminator() =>
        AssertRejected("missing or unknown terminator", Program(Block(null!, Set(Result, One))));

    [Fact]
    public void Rejects_a_method_without_blocks() =>
        AssertRejected("no blocks", Program());

    [Fact]
    public void Rejects_an_assignment_type_mismatch() =>
        AssertRejected("assignment expected Int32 but found Bool", Program(Block(Return, Set(Result, True))));

    [Fact]
    public void Rejects_an_operand_type_mismatch() =>
        AssertRejected(
            "Add operands expected Int32 but found Bool",
            Program(Block(Return, new MirStatement.Assign(Result, new MirRvalue.Binary(MirBinaryOperator.Add, One, True)))));

    [Fact]
    public void Rejects_a_non_boolean_branch_condition() =>
        AssertRejected(
            "branch condition expected Bool but found Int32",
            Program(
                Block(new MirTerminator.CondBranch(One, new BlockId(1), new BlockId(1))),
                Block(Return, Set(Result, One))));

    [Fact]
    public void Rejects_undefined_operators()
    {
        AssertRejected(
            "99 of Int32",
            Program(Block(Return, new MirStatement.Assign(Result, new MirRvalue.Binary((MirBinaryOperator)99, One, One)))));
        AssertRejected(
            "99 of Int32",
            Program(Block(Return, new MirStatement.Assign(Result, new MirRvalue.Unary((MirUnaryOperator)99, One)))));
    }

    [Fact]
    public void Rejects_an_unknown_local() =>
        AssertRejected(
            "unknown local _7",
            Program(Block(Return, Set(Result, new MirOperand.Copy(new Place(new LocalId(7)))))));

    [Fact]
    public void Rejects_returning_an_uninitialized_value() =>
        AssertRejected("_0 may be read before initialization", Program(Block(Return)));

    [Fact]
    public void Rejects_a_value_initialized_on_only_one_branch() =>
        AssertRejected(
            "bb2: _0 may be read before initialization",
            Program(
                Block(new MirTerminator.CondBranch(True, new BlockId(1), new BlockId(2))),
                Block(new MirTerminator.Goto(new BlockId(2)), Set(Result, One)),
                Block(Return)));

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Rejects_a_value_initialized_on_one_branch_regardless_of_visiting_order(bool initializedFirst)
    {
        var initializing = Block(new MirTerminator.Goto(new BlockId(3)), Set(Result, One));
        var empty = Block(new MirTerminator.Goto(new BlockId(3)));

        AssertRejected(
            "bb3: _0 may be read before initialization",
            Program(
                Block(new MirTerminator.CondBranch(True, new BlockId(1), new BlockId(2))),
                initializedFirst ? initializing : empty,
                initializedFirst ? empty : initializing,
                Block(Return)));
    }

    [Fact]
    public void Accepts_a_value_initialized_on_every_branch()
    {
        var program = Program(
            Block(new MirTerminator.CondBranch(True, new BlockId(1), new BlockId(2))),
            Block(new MirTerminator.Goto(new BlockId(3)), Set(Result, One)),
            Block(new MirTerminator.Goto(new BlockId(3)), Set(Result, One)),
            Block(Return));

        Assert.True(MirVerifier.TryVerify(program, out _, out var errors), string.Join('\n', errors));
    }

    [Fact]
    public void Rejects_a_value_initialized_only_inside_a_loop_body() =>
        // bb1 is the loop header: its back edge initializes _0, its entry edge does not.
        AssertRejected(
            "bb3: _0 may be read before initialization",
            Program(
                Block(new MirTerminator.Goto(new BlockId(1))),
                Block(new MirTerminator.CondBranch(True, new BlockId(2), new BlockId(3))),
                Block(new MirTerminator.Goto(new BlockId(1)), Set(Result, One)),
                Block(Return)));

    [Fact]
    public void Rejects_uninitialized_operands_and_arguments()
    {
        var uninitialized = new MirOperand.Copy(Result);
        AssertRejected(
            "bb0: _0 may be read before initialization",
            Program(Block(Return, new MirStatement.Assign(Result, new MirRvalue.Binary(MirBinaryOperator.Add, uninitialized, One)))));
        AssertRejected(
            "bb0: _0 may be read before initialization",
            Program(Block(Return, new MirStatement.Assign(Result, new MirRvalue.Binary(MirBinaryOperator.Add, One, uninitialized)))));
        AssertRejected(
            "bb0: _0 may be read before initialization",
            Program(Block(Return, new MirStatement.Assign(Result, new MirRvalue.Unary(MirUnaryOperator.Negate, uninitialized)))));
        AssertRejected("bb0: _1 may be read before initialization", WithBoolLocal(
            Call(1, [new MirOperand.Copy(BoolLocal)], null), Block(Return, Set(Result, One))));
        AssertRejected("bb0: _1 may be read before initialization", WithBoolLocal(
            Block(new MirTerminator.CondBranch(new MirOperand.Copy(BoolLocal), new BlockId(1), new BlockId(1))),
            Block(Return, Set(Result, One))));
    }

    [Fact]
    public void Rejects_comparison_of_different_types() =>
        AssertRejected("Equal operands expected Int32 but found Bool", WithBoolLocal(
            Block(Return, Set(Result, One), new MirStatement.Assign(BoolLocal, new MirRvalue.Binary(MirBinaryOperator.Equal, One, True)))));

    [Theory]
    [InlineData("main", "does not include its signature")]
    [InlineData("", "does not include its signature")]
    [InlineData("Program.Helper(bool)", "duplicate method name")]
    [InlineData("Program.Ma\0in()", "method name with a zero or half a character")]
    [InlineData(null, "contains null nodes")]
    public void Rejects_invalid_method_names(string? name, string expectedError)
    {
        var program = Program(Block(Return, Set(Result, One)));

        AssertRejected(expectedError, program with { Methods = program.Methods.SetItem(0, program.Methods[0] with { Name = name! }) });
    }

    /// <summary>An attribute cannot have such a string, because its file has UTF-8.</summary>
    [Fact]
    public void Rejects_half_a_character_in_a_method_name()
    {
        var program = Program(Block(Return, Set(Result, One)));

        AssertRejected("method name with a zero or half a character", program with { Methods = program.Methods.SetItem(0, program.Methods[0] with { Name = "Program.\uDE00\uD83D()" }) });
    }

    [Fact]
    public void Rejects_null_nodes()
    {
        var program = Program(Block(Return, Set(Result, One)));
        var main = program.Methods[0];

        AssertRejected("contains null nodes", program with { Methods = [null!] });
        AssertRejected("contains null nodes", program with { Methods = program.Methods.SetItem(0, main with { Blocks = [null!] }) });
        AssertRejected("contains null nodes", program with { Methods = program.Methods.SetItem(0, main with { Locals = [null!] }) });
    }

    [Fact]
    public void Rejects_unreachable_blocks() =>
        AssertRejected("bb1: unreachable block", Program(Block(Return, Set(Result, One)), Block(Return, Set(Result, One))));

    [Fact]
    public void Rejects_invalid_calls()
    {
        AssertRejected("call to unknown method 5", Program(Call(5, [], Result), Block(Return)));
        AssertRejected("wrong argument count", Program(Call(1, [], null), Block(Return, Set(Result, One))));
        AssertRejected("argument 0 expected Bool but found Int32", Program(Call(1, [One], null), Block(Return, Set(Result, One))));
        AssertRejected("has a destination", Program(Call(1, [True], Result), Block(Return)));
        AssertRejected("drops its result", Program(Call(0, [], null), Block(Return, Set(Result, One))));
    }

    [Fact]
    public void Rejects_an_invalid_entry_point()
    {
        var program = Program(Block(Return, Set(Result, One)));

        AssertRejected("entry point 9 does not exist", program with { EntryPoint = new MethodId(9) });
        AssertRejected("entry point must return i32", program with { EntryPoint = new MethodId(1) });
    }

    [Fact]
    public void Rejects_inconsistent_locals()
    {
        var program = Program(Block(Return, Set(Result, One)));
        var main = program.Methods[0];

        MirProgram WithMain(MirMethod method) => program with { Methods = program.Methods.SetItem(0, method) };
        AssertRejected("has invalid type Bool", WithMain(main with { Locals = [new(LocalId.Return, MirType.Bool, MirLocalKind.Return, null)] }));
        AssertRejected("does not match its position", WithMain(main with { Locals = [new(new LocalId(3), MirType.Int32, MirLocalKind.Return, null)] }));
        AssertRejected("has unexpected kind Parameter", WithMain(main with { Locals = main.Locals.Add(new(new LocalId(1), MirType.Int32, MirLocalKind.Parameter, "p")) }));
        AssertRejected("has invalid type Void", WithMain(main with { Locals = main.Locals.Add(new(new LocalId(1), MirType.Void, MirLocalKind.Temporary, null)) }));
    }

    [Fact]
    public void Accepts_owners_that_are_freed_moved_or_replaced_exactly_once()
    {
        AssertOwnersAccepted(Block(Return, New(1), new MirStatement.Drop(Owner(1)), Zero));
        AssertOwnersAccepted(Block(Return, New(1), MoveTo(2, 1), New(1), new MirStatement.Drop(Owner(1)), new MirStatement.Drop(Owner(2)), Zero));
        AssertOwnersAccepted(Block(Return, New(1), Set(FieldOf(1), One), Set(Result, new MirOperand.Copy(FieldOf(1))), new MirStatement.Drop(Owner(1))));
        AssertOwnersAccepted(
            Block(Branch(1, 2), New(1)),
            Block(new MirTerminator.Goto(new BlockId(3)), new MirStatement.Drop(Owner(1))),
            Block(new MirTerminator.Goto(new BlockId(3)), new MirStatement.Drop(Owner(1))),
            Block(Return, Zero));
    }

    [Fact]
    public void Rejects_inexact_ownership()
    {
        AssertOwnersRejected("bb0: returns without ending [_1]", Block(Return, New(1), Zero));
        AssertOwnersRejected("bb0: returns without ending [_2]", Block(Return, New(1), MoveTo(2, 1), Zero));
        AssertOwnersRejected("bb0: drop of _1, which is not live", Block(Return, new MirStatement.Drop(Owner(1)), Zero));
        AssertOwnersRejected(
            "bb0: drop of _1, which is not live",
            Block(Return, New(1), new MirStatement.Drop(Owner(1)), new MirStatement.Drop(Owner(1)), Zero));
        AssertOwnersRejected(
            "bb0: drop of _1, which is not live",
            Block(Return, New(1), MoveTo(2, 1), new MirStatement.Drop(Owner(1)), new MirStatement.Drop(Owner(2)), Zero));
        AssertOwnersRejected("bb0: move from _1, which is not live", Block(Return, MoveTo(2, 1), new MirStatement.Drop(Owner(2)), Zero));
        AssertOwnersRejected("bb0: assignment to live owner _1", Block(Return, New(1), New(1), new MirStatement.Drop(Owner(1)), Zero));
        AssertOwnersRejected("bb0: read of _1, which is not live", Block(Return, Set(Result, new MirOperand.Copy(FieldOf(1)))));
        AssertOwnersRejected("bb0: write to _1, which is not live", Block(Return, Set(FieldOf(1), One), Zero));
        AssertOwnersRejected(
            "bb0: read of _1, which is not live",
            Block(Return, New(1), new MirStatement.Drop(Owner(1)), Set(Result, new MirOperand.Copy(FieldOf(1)))));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Rejects_joins_with_different_live_owners(bool freedFirst)
    {
        var freed = Block(new MirTerminator.Goto(new BlockId(3)), new MirStatement.Drop(Owner(1)));
        var kept = Block(new MirTerminator.Goto(new BlockId(3)));

        // One of the two paths leaks or frees twice, whichever of them the join agrees with.
        foreach (var last in new[] { Block(Return, Zero), Block(Return, new MirStatement.Drop(Owner(1)), Zero) })
        {
            AssertOwnersRejected("expected by bb3", Block(Branch(1, 2), New(1)), freedFirst ? freed : kept, freedFirst ? kept : freed, last);
        }
    }

    [Fact]
    public void Rejects_a_loop_that_frees_an_outer_owner() =>
        AssertOwnersRejected(
            "bb2: live owners and references [] do not match [_1] expected by bb1",
            Block(new MirTerminator.Goto(new BlockId(1)), New(1)),
            Block(Branch(2, 3)),
            Block(new MirTerminator.Goto(new BlockId(1)), new MirStatement.Drop(Owner(1))),
            Block(Return, new MirStatement.Drop(Owner(1)), Zero));

    [Fact]
    public void Rejects_owner_arguments_and_results_that_are_not_tracked()
    {
        MirBlock CallPass(MirOperand argument, params MirStatement[] before) =>
            Call(1, [argument], new Place(Owner(2))) with { Statements = [.. before] };
        var move = new MirOperand.Move(Owner(1));
        var finish = Block(Return, new MirStatement.Drop(Owner(2)), Zero);

        AssertOwnersAccepted(CallPass(move, New(1)), finish);
        AssertOwnersRejected("bb0: move from _1, which is not live", CallPass(move), finish);
        AssertOwnersRejected("returns without ending [_2]", CallPass(move, New(1)), Block(Return, Zero));
        AssertOwnersRejected("bb0: copies _1 of type Owner(0)", CallPass(new MirOperand.Copy(new Place(Owner(1))), New(1)), finish);
        AssertOwnersRejected("argument 0 expected Owner(0) but found Int32", CallPass(One), finish);

        // The callee must return its parameter or free it.
        var program = OwnerProgram(CallPass(move, New(1)), finish);
        var pass = program.Methods[1];
        AssertRejected("return of _0, which is not live", program with { Methods = program.Methods.SetItem(1, pass with { Blocks = [Block(Return, new MirStatement.Drop(Owner(1)))] }) });
        AssertRejected("returns without ending [_1]", program with { Methods = program.Methods.SetItem(1, pass with { Blocks = [Block(Return, New(0))] }) });
    }

    [Fact]
    public void Rejects_invalid_owner_operations()
    {
        AssertOwnersRejected("_0 is not an owner", Block(Return, Zero, new MirStatement.Drop(LocalId.Return)));
        AssertOwnersRejected("_0 is not an owner", Block(Return, Zero, MoveTo(1, 0)));
        AssertOwnersRejected("unknown local _9", Block(Return, Zero, new MirStatement.Drop(Owner(9))));
        AssertOwnersRejected("copies _1 of type Owner(0)", Block(Return, New(1), Set(new Place(Owner(2)), new MirOperand.Copy(new Place(Owner(1)))), Zero));
        AssertOwnersRejected("_1.5 does not exist", Block(Return, New(1), Set(new Place(Owner(1)).Field(new FieldId(5)), One), Zero));
        AssertOwnersRejected("_1.-1 does not exist", Block(Return, New(1), Set(new Place(Owner(1)).Field(new FieldId(-1)), One), Zero));
        AssertOwnersRejected("_0.0 does not exist", Block(Return, Set(new Place(LocalId.Return).Field(new FieldId(0)), One)));
        AssertOwnersRejected("assignment expected Int32 but found Bool", Block(Return, New(1), Set(FieldOf(1), True), Zero));
        AssertOwnersRejected("creation of unknown class 3", Block(Return, new MirStatement.Assign(new Place(Owner(1)), new MirRvalue.Construct(new ClassId(3), [])), Zero));
        AssertOwnersRejected(
            "Equal of Owner(0)",
            Block(Return, New(1), New(2), new MirStatement.Assign(
                Result, new MirRvalue.Binary(MirBinaryOperator.Equal, new MirOperand.Move(Owner(1)), new MirOperand.Move(Owner(2))))));
    }

    [Fact]
    public void Only_the_lowered_phase_contains_scope_ends_and_only_the_elaborated_one_drops()
    {
        var lowered = OwnerProgram(Block(Return, New(1), new MirStatement.StorageDead(Owner(1)), Zero));
        var elaborated = OwnerProgram(Block(Return, New(1), new MirStatement.Drop(Owner(1)), Zero));

        Assert.Empty(MirVerifier.CheckLowered(lowered));
        Assert.Contains("not valid in this phase", Assert.Single(MirVerifier.CheckLowered(elaborated)));
        AssertRejected("_1 is not a reference", lowered);
    }

    [Fact]
    public void Rejects_invalid_classes()
    {
        var program = OwnerProgram(Block(Return, Zero));
        var box = program.Classes[0];

        AssertRejected("class id 4 does not match its position 0", program with { Classes = [box with { Id = new ClassId(4) }] });
        AssertRejected("empty or duplicate class name", program with { Classes = [box, box with { Id = new ClassId(1) }] });
        AssertRejected("empty or duplicate class name", program with { Classes = [box with { Name = "" }] });
        AssertRejected("class name with a zero or half a character", program with { Classes = [box with { Name = "Bo\0x" }] });
        AssertRejected("class name with a zero or half a character", program with { Classes = [box with { Name = "Box\uD83D" }] });
        AssertRejected("class name with a zero or half a character", program with { Classes = [box with { Name = "\uDE00Box" }] });
        AssertRejected("field F has invalid type Void", program with { Classes = [box with { Fields = [new MirField("F", MirType.Void)] }] });
        AssertRejected("field F has invalid type Owner(1)", program with { Classes = [box with { Fields = [new MirField("F", MirType.Owner(new ClassId(1)))] }] });
        AssertRejected("field F has invalid type Struct(0)", program with { Classes = [box with { Fields = [new MirField("F", MirType.Struct(box.Id))] }] });
        AssertRejected("Box: struct contains itself", program with { Classes = [box with { IsStruct = true, Fields = [new MirField("F", MirType.Struct(box.Id))] }] });
        AssertRejected("field F has invalid type Array(Int32)", program with { Classes = [box with { IsStruct = true, Fields = [new MirField("F", MirType.Int32Array)] }] });
        AssertRejected("has invalid type Owner(0)", program with { Classes = [] });
        AssertRejected("contains null nodes", program with { Classes = [null!] });
        AssertRejected("contains null nodes", program with { Classes = default });
    }

    [Fact]
    public void Accepts_references_that_are_used_within_their_loans()
    {
        AssertReferencesAccepted(Block(Return, Borrow(A, N, true), Set(Referent(A), One), End(A), Set(N, One), Zero));
        AssertReferencesAccepted(Block(
            Return, Borrow(B, N, false), Borrow(C, N, false), Set(Result, new MirOperand.Copy(N)), Set(Result, new MirOperand.Copy(Referent(B))), End(B), End(C)));
        AssertReferencesAccepted(Block(Return, New(5), Borrow(A, FieldOf(5), true), Borrow(B, N, false), End(A), new MirStatement.Drop(Owner(5)), End(B), Zero));

        // The loans of arguments end when the call returns, before the result is stored.
        AssertReferencesAccepted(CallSet(A, B, N, Borrow(A, FieldOf(5), true), Borrow(B, N, false)), Block(Return, new MirStatement.Drop(Owner(5)), Zero));

        // Both paths end the loan.
        AssertReferencesAccepted(
            Block(Branch(1, 2), Borrow(A, N, true)),
            Block(new MirTerminator.Goto(new BlockId(3)), End(A)),
            Block(new MirTerminator.Goto(new BlockId(3)), End(A)),
            Block(Return, Set(N, One), Zero));
    }

    [Fact]
    public void Rejects_accesses_that_violate_a_loan()
    {
        AssertReferencesRejected("read of _1 during an exclusive loan", Block(Return, Borrow(A, N, true), Set(Result, new MirOperand.Copy(N)), End(A)));
        AssertReferencesRejected("write to _1 during a loan", Block(Return, Borrow(A, N, true), Set(N, One), End(A), Zero));
        AssertReferencesRejected("write to _1 during a loan", Block(Return, Borrow(B, N, false), Set(N, One), End(B), Zero));
        AssertReferencesRejected("write to _1 during a loan", Block(Return, Borrow(B, N, false), Borrow(C, N, false), End(B), Set(N, One), End(C), Zero));
        AssertReferencesRejected("loan of _1 conflicts with the one of _1", Block(Return, Borrow(A, N, true), Borrow(B, N, false), End(B), End(A), Zero));
        AssertReferencesRejected("loan of _1 conflicts with the one of _1", Block(Return, Borrow(B, N, false), Borrow(A, N, true), End(A), End(B), Zero));
        AssertReferencesRejected("read of _5.0 during an exclusive loan", Block(
            Return, New(5), Borrow(A, FieldOf(5), true), Set(Result, new MirOperand.Copy(FieldOf(5))), End(A), new MirStatement.Drop(Owner(5))));
        AssertReferencesRejected("drop of _5 during a loan", Block(
            Return, New(5), Borrow(B, FieldOf(5), false), new MirStatement.Drop(Owner(5)), End(B), Zero));
        AssertReferencesRejected("move from _5 during a loan", Block(
            Return, New(5), Borrow(B, FieldOf(5), false), MoveTo(6, 5), End(B), new MirStatement.Drop(Owner(6)), Zero));
        AssertReferencesRejected("loan of _1 conflicts with the one of _1", CallSet(A, B, N, Borrow(A, N, true), Borrow(B, N, false)), Block(Return, new MirStatement.Drop(Owner(5)), Zero));
        AssertReferencesRejected("write to _1 during a loan", CallSet(A, B, N, Borrow(C, N, false), Borrow(A, FieldOf(5), true), Borrow(B, N, false)), Block(Return, End(C), new MirStatement.Drop(Owner(5)), Zero));
    }

    [Fact]
    public void Rejects_arguments_that_violate_the_loan_of_an_earlier_argument()
    {
        // static int Use(ref int, Box): frees the object, then writes through the reference.
        var moved = CallWith(MirType.Owner(new ClassId(0)), new MirStatement.Drop(new LocalId(2)), Borrow(A, FieldOf(5), true), new MirOperand.Move(Owner(5)));
        AssertRejected("move from _5 during a loan", moved);

        // static int Use(ref int, int)
        var read = CallWith(MirType.Int32, Zero, Borrow(A, N, true), new MirOperand.Copy(N));
        AssertRejected("read of _1 during an exclusive loan", read);

        static MirProgram CallWith(MirType type, MirStatement first, MirStatement borrow, MirOperand argument)
        {
            var program = ReferenceProgram(
                Call(1, [new MirOperand.Move(A), argument], Result) with { Statements = [New(5), borrow] },
                Block(Return, type.IsOwner ? [] : [new MirStatement.Drop(Owner(5))]));
            var set = program.Methods[1];
            return program with { Methods = program.Methods.SetItem(1, set with
            {
                Locals = set.Locals.SetItem(2, new MirLocal(new LocalId(2), type, MirLocalKind.Parameter, "s")),
                Blocks = [Block(Return, first, Set(Referent(new LocalId(1)), One), End(new LocalId(1)), Zero)],
            }) };
        }
    }

    [Fact]
    public void Rejects_branches_on_dead_objects()
    {
        var branch = new MirTerminator.CondBranch(new MirOperand.Copy(FieldOf(1)), new BlockId(1), new BlockId(1));
        var create = new MirStatement.Assign(new Place(Owner(1)), new MirRvalue.Construct(new ClassId(0), [True]));
        var program = OwnerProgram(Block(branch, create, new MirStatement.Drop(Owner(1))), Block(Return, Zero))
            with { Classes = [new MirClass(new ClassId(0), "Box", [new MirField("Flag", MirType.Bool)])] };
        AssertRejected("bb0: read of _1, which is not live", program);
    }

    [Fact]
    public void Rejects_references_that_are_not_bound()
    {
        AssertReferencesRejected("read of _2, which is not live", Block(Return, Set(Result, new MirOperand.Copy(Referent(A)))));
        AssertReferencesRejected("write to _2, which is not live", Block(Return, Borrow(A, N, true), End(A), Set(Referent(A), One), Zero));
        AssertReferencesRejected("end of _2, which is not live", Block(Return, End(A), Zero));
        AssertReferencesRejected("returns without ending [_2]", Block(Return, Borrow(A, N, true), Zero));
        AssertReferencesRejected("borrow of _5, which is not live", Block(Return, Borrow(A, FieldOf(5), true), End(A), Zero));
        AssertReferencesRejected("move from _3, which is not live", CallSet(A, B, N, Borrow(A, N, true)), Block(Return, new MirStatement.Drop(Owner(5)), Zero));
        AssertReferencesRejected("_2 is bound by more than one statement", Block(Return, Borrow(A, N, true), End(A), Borrow(A, N, true), End(A), Zero));

        // A loop that binds the reference again, and a loop that leaves the loan open on the way back.
        AssertReferencesRejected(
            "expected by bb1",
            Block(new MirTerminator.Goto(new BlockId(1)), Zero),
            Block(Branch(1, 2), Borrow(A, N, true)),
            Block(Return, End(A)));
        AssertReferencesRejected(
            "expected by bb3",
            Block(Branch(1, 2), Borrow(A, N, true), Zero),
            Block(new MirTerminator.Goto(new BlockId(3)), End(A)),
            Block(new MirTerminator.Goto(new BlockId(3))),
            Block(Return));
    }

    [Fact]
    public void Rejects_binding_a_reference_parameter_again()
    {
        var program = ReferenceProgram(Block(Return, Zero));
        var set = program.Methods[1];
        var local = new LocalId(3);
        var rebound = set with
        {
            Locals = set.Locals.Add(new MirLocal(local, MirType.Int32, MirLocalKind.User, "x")),
            Blocks = [Block(Return, Set(new Place(local), One), Borrow(new LocalId(1), new Place(local), true), End(new LocalId(2)), End(new LocalId(1)), Zero)],
        };

        AssertRejected("_1 is bound by more than one statement", program with { Methods = program.Methods.SetItem(1, rebound) });

        // Ended and bound to a local on one path only. At the join, nothing tells which of the two it refers to.
        var parameter = new LocalId(1);
        var onOnePath = rebound with
        {
            Blocks =
            [
                Block(Branch(1, 2), Set(new Place(local), One)),
                Block(new MirTerminator.Goto(new BlockId(2)), End(parameter), Borrow(parameter, new Place(local), true)),
                Block(Return, Set(new Place(local), One), End(new LocalId(2)), End(parameter), Zero),
            ],
        };
        AssertRejected("_1 is bound by more than one statement", program with { Methods = program.Methods.SetItem(1, onOnePath) });
    }

    [Fact]
    public void Rejects_joins_of_references_that_several_statements_bind()
    {
        // The verifier compares only which references are live, so each must always stand for the same loan.
        var program = ReferenceProgram(
            Block(Branch(1, 2), Zero),
            Block(new MirTerminator.Goto(new BlockId(3)), Borrow(B, N, false), Borrow(C, N, false)),
            Block(new MirTerminator.Goto(new BlockId(3)), Borrow(B, N, false), Borrow(C, N, false)),
            Block(Return, End(B), End(C)));

        Assert.False(MirVerifier.TryVerify(program, out _, out var errors));
        Assert.All(errors, e => Assert.Contains("is bound by more than one statement", e));
    }

    [Fact]
    public void Rejects_invalid_reference_operations()
    {
        var useReference = new MirStatement.Assign(new Place(A), new MirRvalue.Use(new MirOperand.Move(D)));
        AssertReferencesRejected("_4 is not an owner", Block(Return, Borrow(D, N, true), useReference, End(A), Zero));
        AssertReferencesRejected("copies _2 of type ExclusiveReference(Int32)", Block(Return, Borrow(A, N, true), Set(Result, new MirOperand.Copy(new Place(A))), End(A)));
        AssertReferencesRejected("writes to *_3, which is read-only", Block(Return, Borrow(B, N, false), Set(Referent(B), One), End(B), Zero));
        AssertReferencesRejected("expected ExclusiveReference(Int32) but found SharedReference(Int32)", Block(Return, Borrow(A, N, false), End(A), Zero));
        AssertReferencesRejected("expected SharedReference(Int32) but found ExclusiveReference(Int32)", Block(Return, Borrow(B, N, true), End(B), Zero));
        AssertReferencesRejected("assignment expected Int32 but found ExclusiveReference(Int32)", Block(Return, Borrow(N.Root, N, true), Zero));
        AssertReferencesRejected("assignment expected Int32 but found Bool", Block(Return, Borrow(A, N, true), Set(Referent(A), True), End(A), Zero));
        AssertReferencesRejected("*_1 does not exist", Block(Return, Set(Referent(N.Root), One), Zero));
        AssertReferencesRejected("*_2.0 does not exist", Block(Return, Set(new Place(A).Referent().Field(new FieldId(0)), One), Zero));

        AssertReferencesRejected("_2 cannot be borrowed", Block(Return, Borrow(A, N, true), Borrow(D, new Place(A), true), End(D), End(A), Zero));
        AssertReferencesRejected("*_3 cannot be borrowed", Block(Return, Borrow(B, N, false), Borrow(A, Referent(B), true), End(A), End(B), Zero));
        AssertReferencesRejected(
            "expected ExclusiveReference(Int32) but found ExclusiveReference(Owner(0))",
            Block(Return, New(5), Borrow(A, new Place(Owner(5)), true), End(A), new MirStatement.Drop(Owner(5)), Zero));

        // Uninitialized variables cannot be borrowed either.
        AssertRejected("_1 may be read before initialization", ReferenceProgram(initializeInteger: false, Block(Return, Borrow(A, N, true), End(A), Zero)));
        AssertReferencesRejected("argument 0 expected ExclusiveReference(Int32) but found SharedReference(Int32)", CallSet(B, C, N, Borrow(B, N, false), Borrow(C, N, false)), Block(Return, Zero));
    }

    [Fact]
    public void Rejects_references_in_fields_and_results()
    {
        var reference = MirType.Reference(MirType.Int32, isExclusive: true);
        var program = ReferenceProgram(Block(Return, Zero));
        var set = program.Methods[1];

        AssertRejected("field F has invalid type ExclusiveReference(Int32)", program with { Classes = [new MirClass(new ClassId(0), "Box", [new MirField("F", reference)])] });
        var twice = MirType.Reference(reference, isExclusive: false);
        AssertRejected("invalid return type SharedReference(ExclusiveReference(Int32))", program with { Methods = program.Methods.SetItem(1, set with
        {
            ReturnType = twice,
            Locals = set.Locals.SetItem(0, new MirLocal(LocalId.Return, twice, MirLocalKind.Return, null)),
        }) });
        var toOwner = MirType.Reference(MirType.Owner(new ClassId(0)), isExclusive: true);
        AssertRejected("overwrites *_1 of type Owner(0)", program with { Methods = program.Methods.SetItem(1, set with
        {
            Locals = set.Locals.SetItem(1, new MirLocal(new LocalId(1), toOwner, MirLocalKind.Parameter, "t")),
        }) });
    }

    [Fact]
    public void Accepts_arrays_that_are_used_and_freed()
    {
        AssertArraysAccepted(Block(
            Return, NewArray(Array, new MirOperand.Copy(N)), Set(Element, One), Set(N, new MirOperand.Copy(Element)), SetLength(N), FreeArray));
        AssertArraysAccepted(Block(Return, NewArray(Array, One), MoveTo(3, 2), new MirStatement.Drop(Owner(3))));
        AssertArraysAccepted(Block(Return, NewArray(Array, One), Borrow(D, Element, true), Set(Referent(D), One), Set(N, One), End(D), FreeArray));
    }

    [Fact]
    public void Rejects_invalid_array_types()
    {
        AssertArraysRejected("index of _2[_5] expected Int32 but found Bool", Block(Return, NewArray(Array, One), Set(new Place(Array).Element(new LocalId(5)), One), FreeArray));
        AssertArraysRejected("index of _2[_3] expected Int32 but found Array(Int32)", Block(Return, NewArray(Array, One), Set(new Place(Array).Element(new LocalId(3)), One), FreeArray));
        AssertArraysRejected("index of _2[_99] expected Int32 but found Void", Block(Return, NewArray(Array, One), Set(new Place(Array).Element(new LocalId(99)), One), FreeArray));
        AssertArraysRejected("_6[_1] does not exist", Block(Return, New(6), Set(new Place(Owner(6)).Element(N.Root), One), new MirStatement.Drop(Owner(6))));
        AssertArraysRejected("_1[_1] does not exist", Block(Return, Set(new Place(N.Root).Element(N.Root), One)));
        AssertArraysRejected("_2.0[_1] does not exist", Block(Return, NewArray(Array, One), Set(new Place(Array).Field(new FieldId(0)).Element(N.Root), One), FreeArray));
        AssertArraysRejected("*_4[_1] does not exist", Block(
            Return, NewArray(Array, One), Borrow(D, Element, true), Set(new Place(D).Referent().Element(N.Root), One), End(D), FreeArray));
        AssertArraysRejected("_2.0 does not exist", Block(Return, NewArray(Array, One), Set(FieldOf(2), One), FreeArray));
        AssertArraysRejected("assignment expected Int32 but found Bool", Block(Return, NewArray(Array, One), Set(Element, True), FreeArray));
        AssertArraysRejected("array length expected Int32 but found Bool", Block(Return, NewArray(Array, True), FreeArray));
        AssertArraysRejected("length of _6 of type Owner(0)", Block(Return, New(6), new MirStatement.Assign(N, new MirRvalue.LengthOf(new Place(Owner(6)))), new MirStatement.Drop(Owner(6))));
        AssertArraysRejected("assignment expected Owner(0) but found Array(Int32)", Block(Return, NewArray(Owner(6), One), new MirStatement.Drop(Owner(6))));
        AssertArraysRejected("assignment expected Array(Int32) but found Owner(0)", Block(Return, New(2), FreeArray));
        AssertArraysRejected("copies _2 of type Array(Int32)", Block(
            Return, NewArray(Array, One), new MirStatement.Assign(new Place(Owner(3)), new MirRvalue.Use(new MirOperand.Copy(new Place(Array)))), FreeArray));
        AssertArraysRejected(
            "expected ExclusiveReference(Int32) but found ExclusiveReference(Array(Int32))",
            Block(Return, NewArray(Array, One), Borrow(D, new Place(Array), true), End(D), FreeArray));

        var program = ArrayProgram(true, Block(Return));
        var main = program.Methods[0];
        AssertRejected("local _2 has invalid type Array", program with { Methods = program.Methods.SetItem(0, main with
        {
            Locals = main.Locals.SetItem(2, main.Locals[2] with { Type = new MirType(MirTypeKind.Array, new ClassId(1)) }),
        }) });
    }

    /// <summary>The backend compares whole types, so a part that does not belong to the kind could change the storage.</summary>
    [Fact]
    public void Rejects_types_with_parts_that_do_not_belong_to_their_kind()
    {
        var id = new ClassId(1);
        var program = ArrayProgram(true, Block(Return));
        program = program with { Classes = [.. program.Classes, new MirClass(id, "Other", [])] };
        var main = program.Methods[0];
        Assert.True(MirVerifier.TryVerify(program, out _, out var errors), string.Join('\n', errors));
        foreach (var type in new[]
        {
            new MirType(MirTypeKind.Int32, id),
            new MirType(MirTypeKind.Bool, id),
            new MirType(MirTypeKind.Bool, Element: MirType.Bool),
            new MirType(MirTypeKind.Double, id),
            new MirType(MirTypeKind.String, Element: MirType.Char),
            new MirType(MirTypeKind.Owner, id, MirType.Bool),
            new MirType(MirTypeKind.Array),
            new MirType(MirTypeKind.Array, id, MirType.Int32),
            MirType.Array(new MirType(MirTypeKind.Int32, id)),
            new MirType(MirTypeKind.SharedReference, id, MirType.Bool),
            new MirType(MirTypeKind.SharedReference),
            MirType.Reference(new MirType(MirTypeKind.Bool, id), isExclusive: true),
            new MirType((MirTypeKind)99),
        })
        {
            AssertRejected($"local _2 has invalid type {type}", program with { Methods = program.Methods.SetItem(0, main with
            {
                Locals = main.Locals.SetItem(2, main.Locals[2] with { Type = type }),
            }) });
            AssertRejected($"invalid return type {type}", program with { Methods = program.Methods.SetItem(0, main with
            {
                ReturnType = type,
                Locals = main.Locals.SetItem(0, main.Locals[0] with { Type = type }),
            }) });
            AssertRejected($"field F has invalid type {type}", program with { Classes = program.Classes.SetItem(1, program.Classes[1] with { Fields = [new MirField("F", type)] }) });
        }
    }

    [Fact]
    public void Rejects_array_accesses_without_a_live_array()
    {
        AssertArraysRejected("write to _2, which is not live", Block(Return, Set(Element, One)));
        AssertArraysRejected("read of _2, which is not live", Block(Return, NewArray(Array, One), FreeArray, Set(N, new MirOperand.Copy(Element))));
        AssertArraysRejected("length of _2, which is not live", Block(Return, NewArray(Array, One), FreeArray, SetLength(N)));
        AssertArraysRejected("borrow of _2, which is not live", Block(Return, Borrow(D, Element, true), End(D)));
        AssertArraysRejected("drop of _2, which is not live", Block(Return, NewArray(Array, One), FreeArray, FreeArray));
        AssertArraysRejected("returns without ending [_2]", Block(Return, NewArray(Array, One)));
        AssertArraysRejected("assignment to live owner _2", Block(Return, NewArray(Array, One), NewArray(Array, One), FreeArray));
        AssertArraysRejected("write to _2, which is not live", Block(Return, NewArray(Array, One), MoveTo(3, 2), Set(Element, One), new MirStatement.Drop(Owner(3))));
    }

    [Fact]
    public void Rejects_array_accesses_that_violate_a_loan()
    {
        AssertArraysRejected("read of _2[_1] during an exclusive loan", Block(
            Return, NewArray(Array, One), Borrow(D, Element, true), Set(N, new MirOperand.Copy(Element)), End(D), FreeArray));
        AssertArraysRejected("length of _2 during an exclusive loan", Block(
            Return, NewArray(Array, One), Borrow(D, Element, true), SetLength(N), End(D), FreeArray));
        AssertArraysRejected("write to _2[_1] during a loan of _2[_1]", Block(Return, NewArray(Array, One), Borrow(D, Element, true), Set(Element, One), End(D), FreeArray));
        AssertArraysRejected("drop of _2 during a loan", Block(Return, NewArray(Array, One), Borrow(D, Element, true), FreeArray, End(D)));
        AssertArraysRejected("index by _1 during an exclusive loan", Block(Return, NewArray(Array, One), Borrow(D, N, true), Set(Element, One), End(D), FreeArray));
        AssertArraysRejected("index by _1 during an exclusive loan", Block(
            Return, NewArray(Array, One), Borrow(D, N, true), Set(Result, new MirOperand.Copy(Element)), End(D), FreeArray));
        AssertArraysRejected("read of _1 during an exclusive loan", Block(
            Return, Borrow(D, N, true), NewArray(Array, new MirOperand.Copy(N)), End(D), FreeArray));
    }

    [Fact]
    public void Rejects_uninitialized_array_indexes_and_lengths()
    {
        string expected = "_1 may be read before initialization";
        AssertRejected(expected, ArrayProgram(false, Block(Return, NewArray(Array, One), Set(Element, One), FreeArray)));
        AssertRejected(expected, ArrayProgram(false, Block(Return, NewArray(Array, One), Set(Result, new MirOperand.Copy(Element)), FreeArray)));
        AssertRejected(expected, ArrayProgram(false, Block(Return, NewArray(Array, new MirOperand.Copy(N)), FreeArray)));
        AssertRejected(expected, ArrayProgram(false, Block(Return, NewArray(Array, One), Borrow(D, Element, true), End(D), FreeArray)));

        // An element does not count as a write of the index or the array.
        AssertRejected(expected, ArrayProgram(false, Block(Return, NewArray(Array, One), Set(Element, new MirOperand.Copy(N)), FreeArray)));
        AssertRejected(expected, ArrayProgram(false, Call(0, [], Element) with { Statements = [NewArray(Array, One)] }, Block(Return, FreeArray)));
    }

    private static readonly LocalId Array = new(2);
    private static readonly Place Element = new Place(Array).Element(new LocalId(1));
    private static readonly MirStatement FreeArray = new MirStatement.Drop(Array);

    private static MirStatement NewArray(LocalId array, MirOperand length) =>
        new MirStatement.Assign(new Place(array), new MirRvalue.AllocateArray(MirType.Int32, length));

    private static MirStatement SetLength(Place destination) => new MirStatement.Assign(destination, new MirRvalue.LengthOf(new Place(Array)));

    private static void AssertArraysAccepted(params MirBlock[] blocks) =>
        Assert.True(MirVerifier.TryVerify(ArrayProgram(true, blocks), out _, out var errors), string.Join('\n', errors));

    private static void AssertArraysRejected(string expectedError, params MirBlock[] blocks) =>
        AssertRejected(expectedError, ArrayProgram(true, blocks));

    /// <summary>
    /// Main with an int <c>_1</c>, arrays <c>_2</c> and <c>_3</c>, an exclusive reference <c>_4</c>, a bool <c>_5</c> and
    /// an owner of an object <c>_6</c>.
    /// </summary>
    private static MirProgram ArrayProgram(bool initializeInteger, params MirBlock[] blocks)
    {
        var owners = OwnerProgram();
        MirType[] types =
        [
            MirType.Int32, MirType.Int32Array, MirType.Int32Array, MirType.Reference(MirType.Int32, isExclusive: true), MirType.Bool,
            owners.Methods[0].Locals[1].Type,
        ];
        MirStatement[] first = initializeInteger ? [Zero, Set(N, One)] : [Zero];
        blocks[0] = blocks[0] with { Statements = [.. first, .. blocks[0].Statements] };
        return owners with
        {
            Methods =
            [
                owners.Methods[0] with
                {
                    Locals =
                    [
                        new MirLocal(LocalId.Return, MirType.Int32, MirLocalKind.Return, null),
                        .. types.Select((type, i) => new MirLocal(new LocalId(i + 1), type, MirLocalKind.User, $"v{i + 1}")),
                    ],
                    Blocks = [.. blocks],
                },
            ],
        };
    }

    private static readonly Place N = new(new LocalId(1));
    private static readonly LocalId A = new(2);
    private static readonly LocalId B = new(3);
    private static readonly LocalId C = new(7);
    private static readonly LocalId D = new(4);

    private static Place Referent(LocalId reference) => new Place(reference).Referent();

    private static MirStatement Borrow(LocalId reference, Place place, bool isExclusive) =>
        new MirStatement.Assign(new Place(reference), new MirRvalue.Borrow(place, isExclusive));

    private static MirStatement End(LocalId reference) => new MirStatement.StorageDead(reference);

    /// <summary>Creates <c>_5</c>, runs the statements and calls method 1 with two references.</summary>
    private static MirBlock CallSet(LocalId target, LocalId source, Place result, params MirStatement[] before) =>
        Call(1, [new MirOperand.Move(target), new MirOperand.Move(source)], result) with { Statements = [New(5), .. before] };

    private static MirProgram ReferenceProgram(params MirBlock[] mainBlocks) => ReferenceProgram(initializeInteger: true, mainBlocks);

    /// <summary>
    /// Main with an int <c>_1</c>, exclusive references <c>_2</c> and <c>_4</c>, shared references <c>_3</c> and
    /// <c>_7</c>, and owners <c>_5</c> and <c>_6</c>, plus <c>static int Set(ref int, in int)</c> as method 1.
    /// </summary>
    private static MirProgram ReferenceProgram(bool initializeInteger, params MirBlock[] mainBlocks)
    {
        var owners = OwnerProgram();
        var box = owners.Methods[0].Locals[1].Type;
        var exclusive = MirType.Reference(MirType.Int32, isExclusive: true);
        var shared = MirType.Reference(MirType.Int32, isExclusive: false);
        if (initializeInteger)
        {
            mainBlocks[0] = mainBlocks[0] with { Statements = [Set(N, One), .. mainBlocks[0].Statements] };
        }

        return owners with
        {
            Methods =
            [
                owners.Methods[0] with
                {
                    Locals =
                    [
                        new MirLocal(LocalId.Return, MirType.Int32, MirLocalKind.Return, null),
                        .. new[] { MirType.Int32, exclusive, shared, exclusive, box, box, shared }
                            .Select((type, i) => new MirLocal(new LocalId(i + 1), type, MirLocalKind.User, $"v{i + 1}")),
                    ],
                    Blocks = [.. mainBlocks],
                },
                new MirMethod(
                    new MethodId(1),
                    "Program.Set(ref i32,in i32)",
                    MirType.Int32,
                    ParameterCount: 2,
                    [
                        new MirLocal(LocalId.Return, MirType.Int32, MirLocalKind.Return, null),
                        new MirLocal(new LocalId(1), exclusive, MirLocalKind.Parameter, "t"),
                        new MirLocal(new LocalId(2), shared, MirLocalKind.Parameter, "s"),
                    ],
                    [Block(Return, Set(Referent(new LocalId(1)), new MirOperand.Copy(Referent(new LocalId(2)))), End(new LocalId(2)), End(new LocalId(1)), Zero)]),
            ],
        };
    }

    private static void AssertReferencesAccepted(params MirBlock[] mainBlocks) =>
        Assert.True(MirVerifier.TryVerify(ReferenceProgram(mainBlocks), out _, out var errors), string.Join('\n', errors));

    private static void AssertReferencesRejected(string expectedError, params MirBlock[] mainBlocks) =>
        AssertRejected(expectedError, ReferenceProgram(mainBlocks));

    private static readonly MirStatement Zero = Set(Result, MirOperand.ConstInt32(0));

    private static LocalId Owner(int index) => new(index);

    private static Place FieldOf(int owner) => new Place(Owner(owner)).Field(new FieldId(0));

    private static MirStatement New(int owner) => new MirStatement.Assign(new Place(Owner(owner)), new MirRvalue.Construct(new ClassId(0), [MirOperand.ConstInt32(0)]));

    private static MirStatement MoveTo(int destination, int source) => Set(new Place(Owner(destination)), new MirOperand.Move(Owner(source)));

    private static MirTerminator Branch(int ifTrue, int ifFalse) => new MirTerminator.CondBranch(True, new BlockId(ifTrue), new BlockId(ifFalse));

    /// <summary>
    /// Main with the given blocks and two owners, <c>_1</c> and <c>_2</c>, of a class with one int field, plus
    /// <c>static Box Pass(Box)</c> as method 1.
    /// </summary>
    private static MirProgram OwnerProgram(params MirBlock[] mainBlocks)
    {
        var box = MirType.Owner(new ClassId(0));
        return new MirProgram(
            [new MirClass(new ClassId(0), "Box", [new MirField("Value", MirType.Int32)])],
            [
                new MirMethod(
                    new MethodId(0),
                    "Program.Main()",
                    MirType.Int32,
                    ParameterCount: 0,
                    [
                        new MirLocal(LocalId.Return, MirType.Int32, MirLocalKind.Return, null),
                        new MirLocal(Owner(1), box, MirLocalKind.User, "a"),
                        new MirLocal(Owner(2), box, MirLocalKind.User, "b"),
                    ],
                    [.. mainBlocks]),
                new MirMethod(
                    new MethodId(1),
                    "Program.Pass(Own<Box>)",
                    box,
                    ParameterCount: 1,
                    [new MirLocal(LocalId.Return, box, MirLocalKind.Return, null), new MirLocal(Owner(1), box, MirLocalKind.Parameter, "p")],
                    [Block(Return, MoveTo(0, 1))]),
            ],
            new MethodId(0));
    }

    private static void AssertOwnersAccepted(params MirBlock[] mainBlocks) =>
        Assert.True(MirVerifier.TryVerify(OwnerProgram(mainBlocks), out _, out var errors), string.Join('\n', errors));

    private static void AssertOwnersRejected(string expectedError, params MirBlock[] mainBlocks) =>
        AssertRejected(expectedError, OwnerProgram(mainBlocks));

    /// <summary>Main with the given blocks, plus <c>static void Helper(bool)</c> as method 1.</summary>
    private static MirProgram Program(params MirBlock[] mainBlocks) => new(
        Classes: [],
        [
            new MirMethod(
                new MethodId(0),
                "Program.Main()",
                MirType.Int32,
                ParameterCount: 0,
                [new MirLocal(LocalId.Return, MirType.Int32, MirLocalKind.Return, null)],
                [.. mainBlocks]),
            new MirMethod(
                new MethodId(1),
                "Program.Helper(bool)",
                MirType.Void,
                ParameterCount: 1,
                [
                    new MirLocal(LocalId.Return, MirType.Void, MirLocalKind.Return, null),
                    new MirLocal(new LocalId(1), MirType.Bool, MirLocalKind.Parameter, "b"),
                ],
                [Block(Return)]),
        ],
        new MethodId(0));

    private static readonly Place BoolLocal = new(new LocalId(1));

    /// <summary><see cref="Program"/> with an additional bool local <c>_1</c> in Main.</summary>
    private static MirProgram WithBoolLocal(params MirBlock[] mainBlocks)
    {
        var program = Program(mainBlocks);
        var main = program.Methods[0];
        var local = new MirLocal(BoolLocal.Root, MirType.Bool, MirLocalKind.Temporary, null);
        return program with { Methods = program.Methods.SetItem(0, main with { Locals = main.Locals.Add(local) }) };
    }

    private static MirBlock Block(MirTerminator terminator, params MirStatement[] statements) => new([.. statements], terminator);

    private static MirBlock Call(int callee, ImmutableArray<MirOperand> arguments, Place? destination) =>
        Block(new MirTerminator.Call(new MethodId(callee), arguments, destination, new BlockId(1), Span: null));

    private static MirStatement Set(Place destination, MirOperand value) =>
        new MirStatement.Assign(destination, new MirRvalue.Use(value));

    private static void AssertRejected(string expectedError, MirProgram program)
    {
        Assert.False(MirVerifier.TryVerify(program, out var verified, out var errors));
        Assert.Null(verified);
        Assert.Contains(errors, e => e.Contains(expectedError, StringComparison.Ordinal));
    }
}

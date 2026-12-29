using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;
using SafeSharp.IR;

namespace SafeSharp.Frontend.Roslyn;

/// <summary>Nullable values, which are structs with a flag and a value, see ADR-0048.</summary>
internal sealed partial class MethodLowerer
{
    private static Place HasValue(Place nullable) => nullable.Field(new FieldId(0));

    /// <summary>Zero if there is none.</summary>
    private static Place StoredValue(Place nullable) => nullable.Field(new FieldId(1));

    private MirOperand WithValue(MirOperand value, MirType nullable) =>
        Evaluate(nullable, new MirRvalue.Construct(nullable.Class, [new MirOperand.ConstBool(true), value]));

    /// <summary>What <c>Value</c> of .NET gives. Null ends the program.</summary>
    private MirOperand ValueOf(MirOperand nullable, MirType type, IOperation operation)
    {
        var place = new Place(ToLocal(nullable, type));
        var getter = SmallTypeOf(type)!.GetMembers("get_Value").OfType<IMethodSymbol>().Single();
        var value = Call(operation, getter, [BorrowReceiver(place, getter, operation)])!;
        EndIfReleased(place);
        return value;
    }

    /// <summary>
    /// The result of a lifted operation: null if one of the nullable operands is null, or else what the operation gives for their values.
    /// Only then it runs, because a division can fail.
    /// </summary>
    private MirOperand Lift(MirType type, (Place Place, MirType Type)[] operands, Func<MirOperand[], MirOperand> compute)
    {
        var result = NewTemporary(type);
        Assign(result, new MirRvalue.Use(MirOperand.DefaultOf(type)));
        var whenPresent = NewBlock();
        var join = NewBlock();
        var isPresent = operands.Where(o => IsNullable(o.Type)).Select(o => (MirOperand)new MirOperand.Copy(HasValue(o.Place))).ToArray().Aggregate(And);
        Terminate(new MirTerminator.CondBranch(isPresent, whenPresent.Id, join.Id));
        _current = whenPresent;
        var value = compute([.. operands.Select(o => IsNullable(o.Type) ? Duplicate(StoredValue(o.Place), ElementType(o.Type, 0)) : Duplicate(o.Place, o.Type)).ToArray()]);
        Assign(result, new MirRvalue.Use(WithValue(value, type)));
        GoTo(join);
        _current = join;
        return Read(result, type);
    }

    private bool IsNullable(MirType type) => SmallTypes.IsNullable(SmallTypeOf(type));

    /// <summary>The type of the value of a nullable one, or the type itself.</summary>
    private MirType UnderlyingType(MirType type) => IsNullable(type) ? ElementType(type, 0) : type;

    private MirOperand LowerLifted(IBinaryOperation binary)
    {
        var (leftType, rightType) = (TypeOf(binary.LeftOperand), TypeOf(binary.RightOperand));
        var left = new Place(ToLocal(LowerValue(binary.LeftOperand), leftType));
        var right = new Place(ToLocal(LowerValue(binary.RightOperand), rightType));
        var type = TypeOf(binary);
        var @operator = ToMirOperator(binary.OperatorKind);
        switch (binary.OperatorKind)
        {
            // Without a value, both have zero.
            case BinaryOperatorKind.Equals or BinaryOperatorKind.NotEquals:
                var areEqual = And(Compare(MirBinaryOperator.Equal, HasValue(left), HasValue(right)), Compare(MirBinaryOperator.Equal, StoredValue(left), StoredValue(right)));
                return binary.OperatorKind == BinaryOperatorKind.Equals ? areEqual : Not(areEqual);

            case BinaryOperatorKind.LessThan or BinaryOperatorKind.LessThanOrEqual or BinaryOperatorKind.GreaterThan or BinaryOperatorKind.GreaterThanOrEqual:
                return And(And(new MirOperand.Copy(HasValue(left)), new MirOperand.Copy(HasValue(right))), Compare(@operator, StoredValue(left), StoredValue(right)));

            default:
                return LowerLifted(binary, binary.OperatorKind, type, (left, leftType), (right, rightType), UnderlyingType(leftType));
        }
    }

    /// <param name="operationType">In which the operation takes place.</param>
    private MirOperand LowerLifted(IOperation operation, BinaryOperatorKind kind, MirType type, (Place Place, MirType Type) left, (Place Place, MirType Type) right, MirType operationType)
    {
        var @operator = OperatorOf(operation, kind, operationType);
        if (@operator is MirBinaryOperator.And or MirBinaryOperator.Or && operationType == MirType.Bool)
        {
            return LowerThreeValued(@operator, type, left, right);
        }

        return Lift(type, [left, right], v =>
        {
            var result = Evaluate(operationType, new MirRvalue.Binary(@operator, ConvertTo(v[0], UnderlyingType(left.Type), operationType, operation), v[1]), SpanOf(operation));
            return ConvertTo(result, operationType, UnderlyingType(type), operation);
        });
    }

    /// <summary>False decides <c>&amp;</c>, and true decides <c>|</c>, also if the other side is null.</summary>
    private MirOperand LowerThreeValued(MirBinaryOperator @operator, MirType type, (Place Place, MirType Type) left, (Place Place, MirType Type) right)
    {
        bool isAnd = @operator == MirBinaryOperator.And;
        var isTrue = Combine(@operator, Is(left, true), Is(right, true));
        var isFalse = Combine(isAnd ? MirBinaryOperator.Or : MirBinaryOperator.And, Is(left, false), Is(right, false));
        return Evaluate(type, new MirRvalue.Construct(type.Class, [Combine(MirBinaryOperator.Or, isTrue, isFalse), isTrue]));

        MirOperand Is((Place Place, MirType Type) operand, bool value)
        {
            bool isNullable = IsNullable(operand.Type);
            var stored = new MirOperand.Copy(isNullable ? StoredValue(operand.Place) : operand.Place);
            var isValue = value ? stored : Not(stored);
            return isNullable ? And(new MirOperand.Copy(HasValue(operand.Place)), isValue) : isValue;
        }

        MirOperand Combine(MirBinaryOperator combined, MirOperand a, MirOperand b) => Evaluate(MirType.Bool, new MirRvalue.Binary(combined, a, b));
    }

    private MirOperand LowerLifted(IUnaryOperation unary)
    {
        var type = TypeOf(unary);
        var operand = new Place(ToLocal(LowerValue(unary.Operand), type));
        var value = ElementType(type, 0);
        MirUnaryOperator? @operator = unary.OperatorKind switch
        {
            UnaryOperatorKind.Minus => value.IsInteger && IsChecked(unary) ? MirUnaryOperator.NegateChecked : MirUnaryOperator.Negate,
            UnaryOperatorKind.BitwiseNegation => MirUnaryOperator.Complement,
            UnaryOperatorKind.Not => MirUnaryOperator.Not,
            UnaryOperatorKind.Plus => null,
            _ => throw Unexpected($"unary operator {unary.OperatorKind}"),
        };
        return Lift(type, [(operand, type)], v => @operator is { } used ? Evaluate(value, new MirRvalue.Unary(used, v[0]), SpanOf(unary)) : v[0]);
    }

    private MirOperand LowerLiftedAssignment(ICompoundAssignmentOperation assignment)
    {
        var type = TypeOf(assignment.Target);
        var valueType = TypeOf(assignment.Value);
        bool isShift = assignment.OperatorKind is BinaryOperatorKind.LeftShift or BinaryOperatorKind.RightShift or BinaryOperatorKind.UnsignedRightShift;
        var operationType = isShift ? Promote(UnderlyingType(type)) : UnderlyingType(valueType);
        return Modify(assignment, assignment.Target, assignment.Value, old =>
        {
            var left = new Place(ToLocal(old, type));
            var right = new Place(ToLocal(LowerValue(assignment.Value), valueType));
            return LowerLifted(assignment, assignment.OperatorKind, type, (left, type), (right, valueType), operationType);
        }).New!;
    }

    private MirOperand LowerLiftedIncrement(IIncrementOrDecrementOperation increment)
    {
        var type = TypeOf(increment.Target);
        var value = ElementType(type, 0);
        var operationType = Promote(value);
        MirOperand one = operationType.IsFloating ? new MirOperand.ConstFloating(operationType, 1) : new MirOperand.ConstInteger(operationType, 1);
        var @operator = OperatorOf(increment, increment.Kind == OperationKind.Increment ? BinaryOperatorKind.Add : BinaryOperatorKind.Subtract, operationType);
        var (before, after) = Modify(increment, increment.Target, value: null, old => Lift(type, [(new Place(ToLocal(old, type)), type)], v =>
            ConvertTo(Evaluate(operationType, new MirRvalue.Binary(@operator, ConvertTo(v[0], value, operationType, increment), one), SpanOf(increment)), operationType, value, increment)));
        return increment.IsPostfix ? before : after!;
    }

    /// <summary>The right side is only evaluated if the left one is null.</summary>
    private MirOperand LowerNullableCoalesce(ICoalesceOperation coalesce)
    {
        var type = TypeOf(coalesce);
        var testedType = TypeOf(coalesce.Value);
        var tested = new Place(ToLocal(LowerValue(coalesce.Value), testedType));
        var result = NewTemporary(type);
        var whenPresent = NewBlock();
        var whenNull = NewBlock();
        var join = NewBlock();
        Terminate(new MirTerminator.CondBranch(new MirOperand.Copy(HasValue(tested)), whenPresent.Id, whenNull.Id));

        _current = whenPresent;
        var value = Duplicate(StoredValue(tested), ElementType(testedType, 0));
        EndIfReleased(tested);
        Assign(result, new MirRvalue.Use(Adapt(value, ElementType(testedType, 0), type, coalesce.Value)));
        GoTo(join);

        _current = whenNull;
        EndIfReleased(tested);
        Assign(result, new MirRvalue.Use(LowerValue(coalesce.WhenNull, type)), SpanOf(coalesce.WhenNull));
        GoTo(join);

        _current = join;
        return Read(result, type);
    }

    /// <summary>C# evaluates the parts of the target once, and assigns only if it is null.</summary>
    /// <returns>Null if nothing uses the value.</returns>
    private MirOperand? LowerNullableAssignment(ICoalesceAssignmentOperation assignment)
    {
        int mark = _open.Count;
        var type = TypeOf(assignment.Target);
        Place before;
        Place? target = null;
        PropertyAccess? access = null;
        if (assignment.Target is IPropertyReferenceOperation { Property: var property } reference && IsComputed(property))
        {
            // As in Modify: the getter can borrow the object exclusively.
            var prepared = PrepareAccess(reference, assignment.Value);
            access = prepared;
            EndGuards(mark);
            var arguments = prepared.Arguments.Select(a => a is MirOperand.Move { Source: var text } ? Duplicate(new Place(text), _locals[text.Index].Type) : a);
            before = new Place(ToLocal(CallAccessor(prepared with { Arguments = [.. arguments] }, prepared.Property.GetMethod!)!, type));
            Guard(prepared.Object, prepared.Instance, isItself: true, assignment.Value);
        }
        else
        {
            var place = LowerPlace(assignment.Target);
            RequireWritable(place, assignment.Target);
            Guard(place, assignment.Target, isItself: false, assignment.Value);
            before = new Place(ToLocal(Duplicate(place, type, assignment.Target), type));
            target = place;
        }

        Place? result = assignment.Parent is IExpressionStatementOperation ? null : NewTemporary(TypeOf(assignment));
        var whenNull = NewBlock();
        var whenPresent = NewBlock();
        var join = NewBlock();
        Terminate(new MirTerminator.CondBranch(new MirOperand.Copy(HasValue(before)), whenPresent.Id, whenNull.Id));

        _current = whenPresent;
        AssignResult(before);
        EndArguments();
        GoTo(join);

        _current = whenNull;
        var value = LowerValue(assignment.Value, type);
        if (result is not null)
        {
            var stored = new Place(ToLocal(value, type));
            AssignResult(stored);
            value = Read(stored, type);
        }

        if (access is { } used)
        {
            CallAccessor(used, used.Property.SetMethod!, value);
        }
        else
        {
            Store(target!.Value, value, SpanOf(assignment.Target));
        }

        GoTo(join);

        _current = join;
        EndIfReleased(before);
        EndTemporaries(mark);
        return result is { } final ? Read(final, TypeOf(assignment)) : null;

        void AssignResult(Place nullable)
        {
            if (result is { } place)
            {
                Assign(place, new MirRvalue.Use(Adapt(Duplicate(nullable, type), type, TypeOf(assignment), assignment)));
            }
        }

        // The setter gets the strings among them.
        void EndArguments()
        {
            foreach (var argument in access?.Arguments ?? [])
            {
                if (argument is MirOperand.Move { Source: var text })
                {
                    End(text);
                }
            }
        }
    }

    /// <summary>Tests a nullable value with <c>is</c>.</summary>
    /// <param name="pattern">A pattern, or the whole test for one with a type.</param>
    private void LowerNullableTest(IOperation value, IOperation pattern, BlockId whenTrue, BlockId whenFalse)
    {
        int mark = _open.Count;
        var place = LowerPlace(value);
        EndGuards(mark);
        var temporaries = _open.Skip(mark).Select(o => o.Local).Reverse().ToArray(); // Every way out ends them.
        _open.RemoveRange(mark, temporaries.Length);
        var type = ElementType(TypeOf(value), 0);
        var matched = NewBlock();
        var other = NewBlock();
        Test(pattern, matched.Id, other.Id);
        foreach (var (block, target) in new[] { (matched, whenTrue), (other, whenFalse) })
        {
            _current = block;
            Array.ForEach(temporaries, End);
            Terminate(new MirTerminator.Goto(target));
        }

        void Test(IOperation tested, BlockId yes, BlockId no)
        {
            switch (tested)
            {
                case IDiscardPatternOperation:
                    Terminate(new MirTerminator.Goto(yes));
                    break;

                case INegatedPatternOperation negated:
                    Test(negated.Pattern, no, yes);
                    break;

                case IBinaryPatternOperation { OperatorKind: BinaryOperatorKind.And } and:
                    var second = NewBlock();
                    Test(and.LeftPattern, second.Id, no);
                    _current = second;
                    Test(and.RightPattern, yes, no);
                    break;

                case IBinaryPatternOperation or:
                    var alternative = NewBlock();
                    Test(or.LeftPattern, yes, alternative.Id);
                    _current = alternative;
                    Test(or.RightPattern, yes, no);
                    break;

                case IConstantPatternOperation { Value: var constant } when NullTest.IsNull(constant):
                    Terminate(new MirTerminator.CondBranch(IsPresent(), no, yes));
                    break;

                case IConstantPatternOperation { Value: var constant }:
                    CompareWith(MirBinaryOperator.Equal, constant, yes, no);
                    break;

                case IRelationalPatternOperation { OperatorKind: var kind, Value: var limit }:
                    CompareWith(ToMirOperator(kind), limit, yes, no);
                    break;

                default:
                    var present = NewBlock();
                    Terminate(new MirTerminator.CondBranch(IsPresent(), present.Id, no));
                    _current = present;
                    if ((tested as IDeclarationPatternOperation)?.DeclaredSymbol is { } declared || (declared = (tested as IRecursivePatternOperation)?.DeclaredSymbol) is not null)
                    {
                        Assign(new Place(DeclarePatternVariable(declared, type)), new MirRvalue.Use(Duplicate(StoredValue(place), type, value)), SpanOf(value));
                    }

                    Terminate(new MirTerminator.Goto(yes));
                    break;
            }
        }

        MirOperand IsPresent() => Evaluate(MirType.Bool, new MirRvalue.Use(new MirOperand.Copy(HasValue(place))), SpanOf(value));

        void CompareWith(MirBinaryOperator @operator, IOperation constant, BlockId yes, BlockId no) => Terminate(new MirTerminator.CondBranch(
            And(IsPresent(), Evaluate(MirType.Bool, new MirRvalue.Binary(@operator, new MirOperand.Copy(StoredValue(place)), Constant(constant.ConstantValue.Value!, type)), SpanOf(value))),
            yes,
            no));
    }
}

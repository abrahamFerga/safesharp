using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Operations;
using SafeSharp.IR;

namespace SafeSharp.Frontend.Roslyn;

internal sealed partial class MethodLowerer
{
    private MirOperand LowerValue(IOperation operation) =>
        LowerExpression(operation) ?? throw Unexpected($"{operation.Kind} without a value");

    /// <param name="type">
    /// The type that the value must have. Other than <see cref="TypeOf(IOperation)"/>, an owner may be allowed to be null or not.
    /// </param>
    private MirOperand LowerValue(IOperation operation, MirType type)
    {
        return LowerSmallValue(operation, type) ?? Fit(LowerValue(operation), TypeOf(operation), type, operation);
    }

    /// <summary>A value with another type, which differs in whether an owner or a string can be null.</summary>
    private MirOperand Fit(MirOperand value, MirType actual, MirType type, IOperation operation)
    {
        if (type == actual)
        {
            return value;
        }

        if (!type.IsReleased)
        {
            return KeepsTypeArguments(actual, type, operation) ? value : Read(NewTemporary(type), type);
        }

        if (type.IsText && value is not MirOperand.ConstNull)
        {
            var text = ToLocal(value, actual);
            return Evaluate(type, type.IsNullable ? new MirRvalue.Wrap(text) : new MirRvalue.Unwrap(text, IsTrusted(operation)), SpanOf(operation));
        }

        if (value is not MirOperand.Move owner)
        {
            Report(
                DiagnosticCodes.MayBeNull,
                DefaultedParameter(operation) is { } parameter
                    ? $"the default value of '{parameter.Name}' can be null, which only '{parameter.Name}?' includes"
                    : $"null is used where {(type.IsText ? "a string" : "an object")} is needed; only a type with '?' includes null",
                operation);
        }
        else if (KeepsTypeArguments(actual, type, operation))
        {
            return Evaluate(type, type.IsNullable ? new MirRvalue.Wrap(owner.Source) : new MirRvalue.Unwrap(owner.Source, IsTrusted(operation)), SpanOf(operation));
        }

        return Read(NewTemporary(type), type);

        // The official compiler converts default to the type parameter.
        static ITypeParameterSymbol? DefaultedParameter(IOperation value) => value switch
        {
            IDefaultValueOperation => value.Type as ITypeParameterSymbol,
            IConversionOperation { IsImplicit: true, Operand: var operand } => DefaultedParameter(operand),
            _ => null,
        };
    }

    /// <summary>
    /// Whether two types differ at most in whether they can be null themselves. C# also converts a <c>Box&lt;Person&gt;</c>
    /// into a <c>Box&lt;Person?&gt;</c> and back, with a warning. Something could then store null where an object is
    /// expected, so this is an error, see ADR-0021. The same is true of a pair with a string, see ADR-0033.
    /// </summary>
    /// <param name="what">What the message is about, if it is not the operation.</param>
    private bool KeepsTypeArguments(MirType? from, MirType? to, IOperation operation, string? what = null)
    {
        if (from is null || to is null || !((from.IsOwner && to.IsOwner) || (from.IsSharedObject && to.IsSharedObject) || (from.Kind == MirTypeKind.Struct && to.Kind == MirTypeKind.Struct)) || Itself(from) == Itself(to))
        {
            return true;
        }

        Report(
            DiagnosticCodes.MayBeNull,
            $"{what ?? $"'{operation.Syntax}'"} is a '{Name(Itself(from))}', but this needs a '{Name(Itself(to))}'; the '?' of a type argument cannot change, because null could then be used as an object; write the type with the same '?' in both places",
            operation);
        return false;

        static MirType Itself(MirType type) => type.IsNullable ? type.Element! : type;

        string Name(MirType type) => type.Kind switch
        {
            // The fields of the library's tuples can always be null, which its own name says.
            MirTypeKind.Struct when SmallTypeOf(type) is { IsTupleType: true } tuple => $"({string.Join(", ", tuple.TypeArguments.Select(a => a.ToDisplayString()))})",
            MirTypeKind.Owner or MirTypeKind.Shared or MirTypeKind.Struct => _symbols.Classes[type.Class.Index].Name,
            MirTypeKind.Nullable => $"{Name(type.Element!)}?",
            MirTypeKind.Array => $"{Name(type.Element!)}[]",
            MirTypeKind.String => "string",
            _ => type.ToString(),
        };
    }

    /// <summary>
    /// Returns null for an expression without a value. Otherwise a constant or a temporary, which nothing changes later;
    /// it is a <see cref="MirOperand.Move"/> if the caller now owns an object or a share of a string.
    /// </summary>
    private MirOperand? LowerExpression(IOperation operation)
    {
        if (operation.ConstantValue is { HasValue: true, Value: { } constant })
        {
            return Constant(constant, TypeOf(operation));
        }

        if (TryLowerSpanOperation(operation, out var ofSpan))
        {
            return ofSpan;
        }

        switch (operation)
        {
            case IConversionOperation { Operand: IThrowOperation thrown }:
                LowerThrow(thrown);
                return Read(NewTemporary(TypeOf(operation)), TypeOf(operation)); // Unreachable.

            case IPropertyReferenceOperation { Property: var property } when PlatformMethods.FindValue(property) is { } function:
                var number = Evaluate(MirType.Int64, new MirRvalue.SystemCall(function, []));
                return ConvertTo(number, MirType.Int64, TypeOf(operation));

            case IFieldReferenceOperation { Field: var field } when PlatformMethods.FindValue(field) is { } function:
                return Evaluate(MirType.Int64, new MirRvalue.SystemCall(function, []));

            case var _ when NullTest.IsNull(operation):
                return MirOperand.DefaultOf(TypeOf(operation));

            case var _ when NullTest.Find(operation) is { } test:
                var isNull = LowerNullTest(test.Owner);
                return test.IsEqual ? isNull : Evaluate(MirType.Bool, new MirRvalue.Unary(MirUnaryOperator.Not, isNull));

            case ICoalesceOperation { Value: IConditionalAccessOperation accessed } coalesce when ConditionalAccess.GivesValue(coalesce):
                return LowerAccess(accessed, TypeOf(coalesce), type => LowerValue(coalesce.WhenNull, type));

            case IConditionalAccessOperation accessed:
                return LowerAccess(accessed, TypeOf(accessed), type => IsNullable(type) ? MirOperand.DefaultOf(type) : new MirOperand.ConstNull(type));

            case IConversionOperation { Operand: ICollectionExpressionOperation collection }:
                return LowerCollection(collection);

            case ICollectionExpressionOperation collection:
                return LowerCollection(collection);

            case IImplicitIndexerReferenceOperation { IndexerSymbol: IMethodSymbol, Argument: IRangeOperation range } slice:
                return LowerTextRange(slice, range);

            case ICoalesceOperation coalesce when SmallTypes.IsNullable(coalesce.Value.Type):
                return LowerNullableCoalesce(coalesce);

            case ICoalesceOperation coalesce:
                return LowerCoalesce(coalesce);

            case ICoalesceAssignmentOperation assignment when SmallTypes.IsNullable(assignment.Target.Type):
                return LowerNullableAssignment(assignment);

            case ICoalesceAssignmentOperation assignment:
                LowerCoalesceAssignment(assignment);
                return null;

            case IDeconstructionAssignmentOperation deconstruction:
                LowerDeconstruction(deconstruction);
                return null;

            case ITupleOperation tuple:
                return LowerTuple(tuple, TypeOf(tuple));

            case IInvocationOperation { Instance: { } instance } call when Comparisons.IsOfTuple(call.TargetMethod):
                return LowerValueMethod(call, call.TargetMethod, instance, call.Arguments, _arguments.Apply(instance.Type!));

            case ITupleBinaryOperation comparison:
                return LowerTupleComparison(comparison);

            case IWithOperation with:
                return LowerWith(with);

            case var _ when SmallTypes.FindEquality(operation) is { } equality:
                return LowerRecordEquality(equality.Left, equality.Right, equality.IsEqual, (operation as IInvocationOperation)?.TargetMethod);

            case IBinaryOperation { IsLifted: true } binary:
                return LowerLifted(binary);

            case IUnaryOperation { IsLifted: true } unary:
                return LowerLifted(unary);

            case ICompoundAssignmentOperation { IsLifted: true } assignment:
                return LowerLiftedAssignment(assignment);

            case IIncrementOrDecrementOperation { IsLifted: true } increment:
                return LowerLiftedIncrement(increment);

            case IIsPatternOperation or IIsTypeOperation:
            case IInvocationOperation { TargetMethod: var method } when PlatformMethods.Find(method) is PlatformMethod.IsNullOrEmpty or PlatformMethod.IsNullOrWhiteSpace:
                return LowerShortCircuitValue(operation);

            case IFieldReferenceOperation { Field: var field } when PlatformMethods.IsEmptyText(field):
                return new MirOperand.ConstString("");

            case IPropertyReferenceOperation { Property: var property } when PlatformMethods.IsLineEnd(property):
                return new MirOperand.LineEnd();

            case IInterpolatedStringOperation:
            case IBinaryOperation when TextOperands.Find(operation) is not null:
                return LowerJoin(operation);

            case IPropertyReferenceOperation { Property: var property } reference when IsLength(property):
                return LowerLength(reference);

            case var _ when _effects.IsLending(operation):
                return LowerRead(operation); // Reports that the object cannot be given away.

            case var _ when PropertyUse.Of(operation) is { Property: var property } && IsComputed(property):
                return LowerPropertyRead(operation);

            case IFieldReferenceOperation { Instance: null, Field: var calculated }:
                return LowerConstantField(calculated);

            case IImplicitIndexerReferenceOperation or IConditionalAccessInstanceOperation:
                return LowerRead(operation);

            case var _ when ReturnsReference(operation):
                return LowerRead(operation);

            case ILocalReferenceOperation or IParameterReferenceOperation or IInstanceReferenceOperation
                or IFieldReferenceOperation or IPropertyReferenceOperation or IArrayElementReferenceOperation:
                return LowerRead(operation);

            case IDefaultValueOperation:
                return MirOperand.DefaultOf(TypeOf(operation));

            case ISimpleAssignmentOperation assignment:
                return LowerAssignment(assignment);

            case ICompoundAssignmentOperation assignment:
                return LowerCompoundAssignment(assignment);

            case IIncrementOrDecrementOperation increment:
                return LowerIncrement(increment);

            case IObjectCreationOperation creation when PlatformMethods.Find(creation.Constructor!) is { } platform:
                return LowerTextCreation(platform, creation);

            case IObjectCreationOperation { Type: INamedTypeSymbol { IsUnion: true }, Constructor: { } constructor, Arguments: [{ Value: var content }] }:
                return LowerUnion(constructor, content);

            case IObjectCreationOperation creation:
                return LowerObjectCreation(creation);

            case IArrayCreationOperation creation:
                return LowerArrayCreation(creation);

            case IConditionalOperation conditional:
                return LowerConditionalValue(conditional);

            case ISwitchExpressionOperation @switch:
                return LowerSwitchExpression(@switch);

            case var _ when InterfaceObjects.FindUpcast(operation) is { } upcast:
                return LowerUpcast(upcast);

            case IConversionOperation conversion when conversion.GetConversion().IsUnion:
                return LowerUnion(conversion.OperatorMethod!, conversion.Operand);

            case IConversionOperation conversion when SmallTypes.IsTupleOrNullable(conversion.Operand.Type) || SmallTypes.IsTupleOrNullable(conversion.Type):
                return LowerSmallConversion(conversion);

            case IConversionOperation conversion when TypeOf(conversion) is { Kind: MirTypeKind.Struct } type:
                return LowerValue(conversion.Operand, type);

            case IConversionOperation conversion:
                return ConvertTo(LowerValue(conversion.Operand), TypeOf(conversion.Operand), TypeOf(conversion), conversion);

            case IUnaryOperation unary:
                return LowerUnary(unary);

            case IBinaryOperation { OperatorKind: BinaryOperatorKind.ConditionalAnd or BinaryOperatorKind.ConditionalOr }:
                return LowerShortCircuitValue(operation);

            case IBinaryOperation { OperatorMethod: { } method } binary when SubsetTypes.IsOperator(method):
                return CallOperator(binary, method, binary.LeftOperand, binary.RightOperand);

            case IBinaryOperation binary when SharedComparison.Find(binary) is { } comparison:
                return KeepsTypeArguments(TypeOf(comparison.Left), TypeOf(comparison.Right), binary, $"'{comparison.Left.Syntax}'")
                    ? LowerTextComparison(ToMirOperator(binary.OperatorKind), comparison.Left, comparison.Right)
                    : new MirOperand.ConstBool(false);

            case IBinaryOperation binary when TypeOf(binary.LeftOperand).IsText:
                return LowerTextComparison(ToMirOperator(binary.OperatorKind), binary.LeftOperand, binary.RightOperand);

            case IBinaryOperation binary:
                var left = LowerValue(binary.LeftOperand);
                var right = LowerValue(binary.RightOperand);
                return Evaluate(TypeOf(binary), new MirRvalue.Binary(OperatorOf(binary, binary.OperatorKind, TypeOf(binary)), left, right), SpanOf(binary));

            case IInvocationOperation called when Delegates.IsCall(called):
                return LowerDelegateCall(called);

            case IInvocationOperation invocation when PlatformMethods.Find(invocation.TargetMethod) is { } platform:
                return LowerPlatformCall(platform, invocation);

            case IInvocationOperation invocation when LendingMember.Find(invocation.TargetMethod) is { } lending:
                return LowerLendingCall(invocation, lending);

            case IInvocationOperation invocation when StandardLibrary.FindMemberOfValue(invocation.TargetMethod) is { } member:
                return LowerMemberOfValue(invocation, member);

            case IInvocationOperation { Instance: { } taken } invocation when StandardLibrary.FindTaking(_arguments.Apply(invocation.TargetMethod)) is { } taking:
                int mark = _open.Count;
                var whole = IsPlace(taken) ? ReadPlace(LowerPlace(taken), taken, mark, StandardLibrary.ReasonToTake(invocation.TargetMethod)) : LowerValue(taken);
                return Call(invocation, taking, [whole]);

            case IInvocationOperation invocation:
                return LowerCall(invocation, invocation.TargetMethod, invocation.Instance, invocation.Arguments);

            default:
                throw Unexpected($"expression {operation.Kind}");
        }
    }

    /// <param name="value">As the official compiler represents it: boxed, with the underlying type of an enum.</param>
    private static MirOperand Constant(object value, MirType type) => value switch
    {
        bool constant => new MirOperand.ConstBool(constant),
        string constant => new MirOperand.ConstString(constant),
        char constant => new MirOperand.ConstInteger(type, constant),
        ulong constant => new MirOperand.ConstInteger(type, unchecked((long)constant)),
        sbyte or byte or short or ushort or int or uint or long => new MirOperand.ConstInteger(type, Convert.ToInt64(value, null)),
        float constant => new MirOperand.ConstFloating(type, constant),
        double constant => new MirOperand.ConstFloating(type, constant),
        _ => throw Unexpected($"a constant of type {value.GetType().Name}"),
    };

    /// <summary>
    /// An expression statement, or the value of a discard. If it is an owner in a place, such as an element, a field or an
    /// object that a method lends, C# only loads it, so it stays where it is: this is an access, and not a move, see
    /// ADR-0026. The same holds for each value of a conditional expression. A new object is freed at once.
    /// <see cref="MethodEffects"/> infers the same.
    /// </summary>
    private void LowerUnused(IOperation operation)
    {
        if (operation is IConditionalAccessOperation access)
        {
            var end = NewBlock();
            LowerAccess(access, end.Id, result =>
            {
                if (result.Type!.SpecialType == SpecialType.System_Void)
                {
                    LowerExpression(result);
                }
                else
                {
                    LowerUnused(result);
                }
            });
            GoTo(end);
            _current = end;
        }
        else if (operation is IConditionalOperation { IsRef: false, WhenFalse: { } whenFalse } conditional && IsMoved(TypeOf(conditional)))
        {
            // Only the chosen value is loaded, and it stays where it is.
            var whenTrueBlock = NewBlock();
            var whenFalseBlock = NewBlock();
            var join = NewBlock();
            LowerCondition(conditional.Condition, whenTrueBlock.Id, whenFalseBlock.Id);
            _current = whenTrueBlock;
            LowerUnused(conditional.WhenTrue);
            GoTo(join);
            _current = whenFalseBlock;
            LowerUnused(whenFalse);
            GoTo(join);
            _current = join;
        }
        else if (IsMoved(TypeOf(operation)) && IsPlace(operation))
        {
            int mark = _open.Count;
            var place = LowerPlace(operation); // Can end the block, with a call.
            _current.Statements.Add(new MirStatement.Check(place, SpanOf(operation)));
            EndTemporaries(mark);
        }
        else if (LowerExpression(operation) is MirOperand.Move unused)
        {
            End(unused.Source);
        }
    }

    /// <summary>Whether reading a value moves it: an owner, or a struct with one, see ADR-0030.</summary>
    private bool IsMoved(MirType type) => type.IsOwner || _symbols.IsMovedStruct(type);

    /// <summary>Whether a message can advise to assign something else to a place, as far as its fields and properties say.</summary>
    private static bool CanAssign(IOperation place) => place switch
    {
        ILocalReferenceOperation { Local.RefKind: not RefKind.RefReadOnly } or IParameterReferenceOperation { Parameter.RefKind: RefKind.None or RefKind.Ref or RefKind.Out }
            or IInstanceReferenceOperation => true,
        IFieldReferenceOperation { Field.IsReadOnly: false, Instance: var container } => container is not { Type.IsValueType: true } || CanAssign(container),
        IPropertyReferenceOperation { Property.SetMethod.IsInitOnly: false, Instance: var container } => container is not { Type.IsValueType: true } || CanAssign(container),
        _ => false,
    };

    private MirOperand LowerRead(IOperation operation)
    {
        int mark = _open.Count;
        return ReadPlace(LowerPlace(operation), operation, mark);
    }

    /// <summary>For a message about an argument of a delegate of the library, which takes its objects.</summary>
    private static string DelegateInstead(IOperation argument) =>
        argument.Parent is IArgumentOperation { Parameter.RefKind: RefKind.None, Parent: IInvocationOperation { TargetMethod: { MethodKind: MethodKind.DelegateInvoke, ContainingType: { } type, ReturnType: var result } } } && !SubsetTypes.IsDeclaredHere(type)
            ? $", which '{type.Name}' cannot; declare a delegate of your own, such as '{result.SpecialType switch
            {
                SpecialType.System_Void => "delegate void Use<T>(in T item);",
                SpecialType.System_Boolean => "delegate bool Test<T>(in T item);",
                _ => "delegate R Map<T, R>(in T item);",
            }}'"
            : "";

    /// <param name="place">Where the operation finds its value.</param>
    /// <param name="mark">The temporaries from there on end after this.</param>
    /// <param name="reason">Why this moves the value, for a message, if the operation does not show it.</param>
    private MirOperand ReadPlace(Place place, IOperation operation, int mark, string reason = "")
    {
        var type = TypeOf(operation);
        MirRvalue read;
        if (IsLentObject(place))
        {
            string borrowed = IsLentToLambda(place) ? $"it is a parameter of a '{_lambda!.Type.Name}', which only looks at its objects"
                : operation is ILocalReferenceOperation { Local: var borrower } && _effects.BorrowsFromArray(borrower)
                ? "it borrows an object that stays in its array; use it here, or take the object out with a method that has a 'ref' parameter and puts null in its place"
                : SubsetTypes.IsThis(operation) ? "a method only borrows its object, which stays with its owner; use it here"
                : operation is ILocalReferenceOperation { Local: var element } && Sequences.IsElementVariable(element) && _effects.CollectionOf(operation) is null
                ? $"a sequence only lends its elements; use it here, or pass it on with 'in'{DelegateInstead(operation)}{(operation.Parent is IReturnOperation ? "; to return it, go through the array or collection itself" : "")}"
                : _effects.CollectionOf(operation) is not { } collection ? $"its object is only lent to this method; use it here, or {(operation is IPropertyReferenceOperation or IInvocationOperation ? "put it into a variable and pass that" : "pass it")} on with 'in'"
                : SubsetTypes.IsSharedObject(collection) ? "others can have the same Shared; use its object here, or pass the Shared itself on"
                : $"its object stays in the {StandardLibrary.FindClass(collection)!.Name}; use it here"
                    + (StandardLibrary.FindTaker(collection) is { } taker ? $", or take it out with '{taker}'" : $", or keep the objects in {ArrayInstead(collection)}a Stack or Queue to take them out")
                    + (MethodEffects.LendingInstead(operation) is { } lending ? $"; {lending}" : "");
            Report(DiagnosticCodes.MoveOutOfBorrow, $"'{operation.Syntax}' cannot be given away, because {borrowed}", operation);
            EndTemporaries(mark);
            return Read(NewTemporary(type), type);
        }

        bool isStruct = _symbols.IsMovedStruct(type);
        if (IsMoved(type) && place.Path.Any(p => p is MirProjection.Index))
        {
            // The compiler cannot follow which index has a gap, see ADR-0026.
            Report(
                DiagnosticCodes.MoveOutOfBorrow,
                $"'{operation.Syntax}' cannot be moved out of its array; take it out with a method that has a 'ref' parameter and puts {(SubsetTypes.IsUnion(operation.Type) ? "another union" : isStruct ? "'default'" : "null")} in its place{(MethodEffects.LendingInstead(operation) is { } lending ? $"; {lending}" : "")}{reason}",
                operation);
            EndTemporaries(mark);
            return Read(NewTemporary(type), type);
        }

        if (isStruct && place.IsReferent && _lambda is null && operation.Parent is IReturnOperation)
        {
            // The analysis would find it as well, but it cannot say what to do. C# allows a reference to neither a part of a struct's
            // 'this' nor a property.
            bool isShared = _locals[place.Root.Index].Type.Kind == MirTypeKind.SharedReference;
            string advice = _effects.TestedFor(operation) is { } tested
                    ? "return the parts that the caller needs"
                        + (CanAssign(tested) ? $", or assign another union to '{tested.Syntax}' before you return it" : "")
                : operation is IPropertyReferenceOperation { Property: { SetMethod: null or { IsInitOnly: true }, RefKind: RefKind.None } }
                    ? "use it in place, or make it a field and return a reference with 'ref readonly'"
                : IsPartOfThis(operation) ? "return the parts that the caller needs, or let the method return nothing and the caller use its own variable"
                : operation is IPropertyReferenceOperation { Property.RefKind: RefKind.None }
                    ? "move the struct into a variable and assign another one before you return it"
                : isShared || !CanAssign(operation) ? "return a reference with 'ref readonly'"
                : "return a reference with 'ref readonly', or move the struct into a variable and assign another one before you return it";
            Report(
                DiagnosticCodes.MoveOutOfBorrow,
                $"'{operation.Syntax}' cannot be given away, because C# would copy the object in the struct; {advice}",
                operation);
            EndTemporaries(mark);
            return Read(NewTemporary(type), type);
        }

        if (IsMoved(type) && !(type.IsOwner && type.IsNullable) && _lambda is not null && place.IsReferent
            && place.Path.Length == 1 && _lambda.Captured.Any(c => c.Variable is { } captured && _variables[captured] == place.Root))
        {
            Report(
                DiagnosticCodes.MoveOutOfBorrow,
                $"'{operation.Syntax}' cannot be given away in a lambda, because the lambda can be called again; pass it on with 'in' or 'ref', or declare it with a type that can be null{reason}",
                operation);
            EndTemporaries(mark);
            return Read(NewTemporary(type), type);
        }

        bool isContent = type is { IsOwner: true, IsNullable: false } && (SmallTypes.IsElement(operation) || operation is IPropertyReferenceOperation { Property: var property } && SubsetTypes.IsContentOfCase(property));
        if ((isStruct || isContent || type is { IsOwner: true, IsNullable: true }) && !place.IsLocal)
        {
            if (_method.IsReadOnly && IsPartOfThis(operation))
            {
                // MIR does not know this, because a method that changes the object of a field also borrows its struct exclusively.
                Report(
                    DiagnosticCodes.SharedMutation,
                    $"'{operation.Syntax}' cannot be moved from here, because a 'readonly' method only reads its struct; use the object here, return it to lend it, or remove 'readonly'{reason}",
                    operation);
            }
            else
            {
                RequireWritable(place, operation, "moved from", reason);
            }

            read = new MirRvalue.Take(place);
            if (isContent)
            {
                // Its field can be null, so that it can be left without an object.
                var content = NewTemporary(MirType.Nullable(type));
                Assign(content, new MirRvalue.Take(place.WithoutNonNull()), SpanOf(operation));
                read = new MirRvalue.Unwrap(content.Root, IsTrusted: true);
            }
        }
        else if (_symbols.IsShared(type))
        {
            read = new MirRvalue.Share(place);
        }
        else
        {
            if (!type.IsCopy && !place.IsLocal)
            {
                // C# allows no reference to a property.
                string advice = MethodEffects.LendingInstead(operation) is { } lending
                        ? lending + (operation is not IPropertyReferenceOperation ? ", or declare the place as nullable" : CanAssign(operation) ? ", or declare the property as nullable" : "")
                    : "use it in place without a variable, " + (operation is not IPropertyReferenceOperation ? "borrow it, or declare the place as nullable"
                    : CanAssign(operation) ? "make it a field, which can be borrowed, or declare the property as nullable"
                    : "or make it a field, which can be borrowed");
                Report(
                    DiagnosticCodes.MoveOutOfBorrow,
                    $"'{operation.Syntax}' cannot be moved, because the place that owns the object would be left without one; {advice}",
                    operation);
            }

            read = new MirRvalue.Use(_symbols.IsCopied(type) ? new MirOperand.Copy(place) : new MirOperand.Move(place.Root));
        }

        var value = Evaluate(type, read, SpanOf(operation));
        EndTemporaries(mark);
        return value;
    }

    /// <summary>For a list, whose objects a program may want to sort or swap: an array with the same elements.</summary>
    private static string ArrayInstead(ITypeSymbol collection) =>
        StandardLibrary.FindClass(collection)!.Name == "List" && ((INamedTypeSymbol)collection).TypeArguments[0] is not ITypeParameterSymbol and var element
            ? $"an array such as '{ProgramSymbols.NameOf(element.WithNullableAnnotation(NullableAnnotation.None))}?[]', "
            : "";

    /// <summary>Whether a place is in the struct of the method itself, and not in an object that this refers to.</summary>
    private static bool IsPartOfThis(IOperation place) => place switch
    {
        IInstanceReferenceOperation { ReferenceKind: InstanceReferenceKind.ContainingTypeInstance } => true,
        IFieldReferenceOperation { Instance: { Type.IsValueType: true } container } => IsPartOfThis(container),
        IPropertyReferenceOperation { Instance: { Type.IsValueType: true } container } => IsPartOfThis(container),
        _ => false,
    };

    /// <summary>
    /// Whether an owner is null. The comparison is the last statement, so that analyses can see what a branch on it says
    /// about the place.
    /// </summary>
    private MirOperand LowerNullTest(IOperation owner)
    {
        int mark = _open.Count;
        var place = LowerPlace(owner);
        var span = SpanOf(owner);
        if (TypeOf(place) is { } type && IsNullable(type)) // Also if the program says T.
        {
            var isMissing = Evaluate(MirType.Bool, new MirRvalue.Unary(MirUnaryOperator.Not, new MirOperand.Copy(HasValue(place))), span);
            EndTemporaries(mark);
            return isMissing;
        }

        MirOperand isNull;
        if (TypeOf(place) is { IsNullable: true })
        {
            isNull = Evaluate(MirType.Bool, new MirRvalue.IsNull(place), span);
        }
        else
        {
            // Still an access, which a move or loan can forbid.
            _current.Statements.Add(new MirStatement.Check(place, span));
            isNull = new MirOperand.ConstBool(false);
        }

        EndTemporaries(mark);
        return isNull;
    }

    /// <summary>
    /// The value of an expression for an operation that only reads it and is then done. For a string, the caller ends the
    /// temporaries after that operation.
    /// </summary>
    /// <param name="isReadNext">
    /// Whether nothing can change a variable between now and the operation. Then a string in one needs no share.
    /// </param>
    private MirOperand LowerForReading(IOperation operation, bool isReadNext = false)
    {
        if (!TypeOf(operation).IsCounted)
        {
            return LowerValue(operation);
        }

        return operation.ConstantValue is { HasValue: true, Value: { } constant }
            ? Constant(constant, MirType.String)
            : new MirOperand.Copy(isReadNext && IsTextPlace(operation) ? LowerPlace(operation) : LowerCopy(operation));
    }

    /// <summary>For strings and shared objects. The left one is shared if the right operand could change its variable.</summary>
    private MirOperand LowerTextComparison(MirBinaryOperator @operator, IOperation first, IOperation second)
    {
        int mark = _open.Count;
        bool isRightConstant = second.ConstantValue.HasValue;
        var left = LowerForReading(first, isReadNext: isRightConstant);
        var right = LowerForReading(second, isReadNext: true);
        var areEqual = Evaluate(MirType.Bool, new MirRvalue.Binary(@operator, left, right), SpanOf(isRightConstant ? first : second));
        EndTemporaries(mark);
        return areEqual;
    }

    private MirOperand LowerLength(IPropertyReferenceOperation reference)
    {
        int mark = _open.Count;
        var measured = LowerObject(reference.Instance!);
        var length = Evaluate(MirType.Int32, new MirRvalue.LengthOf(measured), SpanOf(reference));
        EndTemporaries(mark);
        return length;
    }

    /// <summary>
    /// C# evaluates the receiver of a field or element and the index before the assigned value, and checks the index of
    /// an element itself after it. The place here is only used after the value, so a guard ensures that the value does
    /// not replace an object on the way to the place.
    /// </summary>
    private MirOperand? LowerAssignment(ISimpleAssignmentOperation assignment)
    {
        if (assignment.Target is IDiscardOperation)
        {
            return LowerExpression(assignment.Value);
        }

        if (assignment.IsRef)
        {
            LowerRebind(assignment);
            return null;
        }

        if (assignment.Target is ILocalReferenceOperation { Local: var local } && _effects.IsLentLocal(local))
        {
            LowerMoveOn(assignment, local);
            return null;
        }

        int mark = _open.Count;
        if (PropertyUse.Of(assignment.Target) is { Property: var property } && IsComputed(property))
        {
            var access = PrepareAccess(assignment.Target, assignment.Value);
            var setter = access.Property.SetMethod!;
            var assigned = LowerValue(assignment.Value, ToMirType(setter.Parameters[^1].Type));
            EndGuards(mark);
            var given = ResultOf(assignment, assigned);
            CallAccessor(access, setter, assigned);
            EndTemporaries(mark);
            return given;
        }

        var type = TypeOf(assignment.Target);
        var target = StoredPlace(LowerPlace(assignment.Target), assignment.Target);
        RequireWritable(target, assignment.Target);
        Check(LoadedBeforeValue(target), assignment.Target);
        CheckBeforeValue(assignment.Target, target, assignment.Value);
        Guard(target, assignment.Target, isItself: false, assignment.Value);
        var value = LowerValue(assignment.Value, type);
        EndGuards(mark);
        var result = ResultOf(assignment, value);
        Store(target, Fit(value, type, TypeOf(target) ?? type, assignment.Target), SpanOf(assignment.Target));
        EndTemporaries(mark);
        return IsMoved(type) ? null : result;
    }

    /// <summary>Assigns a value to a place that already has one.</summary>
    private void Store(Place target, MirOperand value, SourceSpan? span) =>
        _current.Statements.Add(TypeOf(target) is { } type && _symbols.IsReleased(type) && !target.IsLocal
            ? new MirStatement.Replace(target, value, span)
            : new MirStatement.Assign(target, new MirRvalue.Use(value), span));

    /// <summary>The value of an assignment. For a string, it is another share than the one that the target gets.</summary>
    /// <returns>Null for a string that nothing uses.</returns>
    private MirOperand? ResultOf(IOperation assignment, MirOperand value)
    {
        if (value is not MirOperand.Move { Source: var source } || !_symbols.IsShared(_locals[source.Index].Type))
        {
            return value;
        }

        return assignment.Parent is IExpressionStatementOperation or IObjectOrCollectionInitializerOperation
            ? null
            : Evaluate(_locals[source.Index].Type, new MirRvalue.Share(new Place(source)));
    }

    /// <summary>
    /// What C# loads of an assigned place before it evaluates the value: the object of a field and the array of an element,
    /// but nothing in them. For a field of a struct, this is the place itself. Without an object there, only the way to it is loaded: the
    /// assignment is what fills it again.
    /// </summary>
    private Place LoadedBeforeValue(Place target) => target.Path switch
    {
        [.., MirProjection.NonNull, _] => target.Prefix(target.Path.Length - 2),
        [.., MirProjection.Index] => target.Prefix(target.Path.Length - 1),
        var path when TypeOf(target) is { } type && IsMoved(type) => target.Prefix(path.Length - path.Reverse().TakeWhile(p => p is not (MirProjection.NonNull or MirProjection.Index)).Count()),
        _ => target,
    };

    /// <param name="operands">Passed by value, as validation checked.</param>
    private MirOperand CallOperator(IOperation operation, IMethodSymbol @operator, params ReadOnlySpan<IOperation> operands)
    {
        var method = _arguments.Apply(@operator);
        var arguments = new MirOperand[operands.Length];
        for (int i = 0; i < operands.Length; i++)
        {
            arguments[i] = LowerArgument(operands[i], _symbols.ToMirType(method.Parameters[i].Type));
        }

        return Call(operation, method, [.. arguments])!;
    }

    /// <summary>C# reads the target before it evaluates the value, and evaluates the parts of the target only once.</summary>
    /// <returns>Null for a string that nothing uses.</returns>
    private MirOperand? LowerCompoundAssignment(ICompoundAssignmentOperation assignment)
    {
        var type = TypeOf(assignment.Target);
        if (TextOperands.Find(assignment) is [_, var added])
        {
            return Modify(assignment, assignment.Target, assignment.Value, old =>
            {
                int mark = _open.Count;
                var before = new Place(((MirOperand.Move)old).Source);
                _open.Add((before.Root, IsGuard: false));
                return Join(mark, [new MirPiece.Value(new MirOperand.Copy(before)), .. LowerPieces(added)]);
            }).New;
        }

        if (assignment.OperatorMethod is { } method)
        {
            // The target converts to the first parameter, and the result converts back.
            var @operator = _arguments.Apply(method);
            return Modify(assignment, assignment.Target, assignment.Value, old =>
            {
                var left = Convert(old, type, _symbols.ToMirType(@operator.Parameters[0].Type));
                var right = LowerArgument(assignment.Value, _symbols.ToMirType(@operator.Parameters[1].Type));
                var result = Call(assignment, @operator, [left, right])!;
                return Convert(result, _symbols.ToMirType(@operator.ReturnType), type);

                MirOperand Convert(MirOperand operand, MirType from, MirType to) => to.IsText ? Fit(operand, from, to, assignment) : ConvertTo(operand, from, to, assignment);
            }).New;
        }

        bool isShift = assignment.OperatorKind is BinaryOperatorKind.LeftShift or BinaryOperatorKind.RightShift or BinaryOperatorKind.UnsignedRightShift;
        var operationType = isShift ? Promote(type) : TypeOf(assignment.Value);
        return Modify(assignment, assignment.Target, assignment.Value, old =>
        {
            var left = ConvertTo(old, type, operationType, assignment);
            var right = LowerValue(assignment.Value);
            var result = Evaluate(operationType, new MirRvalue.Binary(OperatorOf(assignment, assignment.OperatorKind, operationType), left, right), SpanOf(assignment));
            return ConvertTo(result, operationType, type, assignment);
        }).New;
    }

    private MirOperand LowerIncrement(IIncrementOrDecrementOperation increment)
    {
        var type = TypeOf(increment.Target);
        var operationType = Promote(type);
        MirOperand one = operationType.IsFloating ? new MirOperand.ConstFloating(operationType, 1) : new MirOperand.ConstInteger(operationType, 1);
        var @operator = OperatorOf(increment, increment.Kind == OperationKind.Increment ? BinaryOperatorKind.Add : BinaryOperatorKind.Subtract, operationType);
        var (before, after) = Modify(increment, increment.Target, value: null, old =>
            ConvertTo(
                Evaluate(operationType, new MirRvalue.Binary(@operator, ConvertTo(old, type, operationType, increment), one), SpanOf(increment)),
                operationType,
                type,
                increment));
        return increment.IsPostfix ? before : after!;
    }

    /// <summary>
    /// Reads a place or property, and stores what <paramref name="compute"/> returns for it, which also gets a share of its own
    /// if the value is a string.
    /// </summary>
    /// <param name="assignment">The whole expression.</param>
    /// <param name="value">An expression that <paramref name="compute"/> evaluates.</param>
    /// <returns>The new value is null for a string that nothing uses.</returns>
    private (MirOperand Old, MirOperand? New) Modify(IOperation assignment, IOperation operation, IOperation? value, Func<MirOperand, MirOperand> compute)
    {
        int mark = _open.Count;
        MirOperand before;
        MirOperand? result;
        if (PropertyUse.Of(operation) is { Property: var property } && IsComputed(property))
        {
            var access = PrepareAccess(operation, value);

            // A getter that changes its object borrows it exclusively, which a guard of the object forbids. The getter
            // cannot replace the object, nor anything on the way to it: a method only reaches what its object and its
            // arguments lead to, and the validator only lets values be the arguments of an indexer here. So the guards end
            // for the call, and start again for the value.
            EndGuards(mark);
            before = CallAccessor(access with { Arguments = [.. access.Arguments.Select(ShareOf)] }, access.Property.GetMethod!)!;
            Guard(access.Object, access.Instance, isItself: true, value);
            var after = compute(before);
            EndGuards(mark);
            result = ResultOf(assignment, after);
            CallAccessor(access, access.Property.SetMethod!, Stored(after, ToMirType(access.Property.SetMethod!.Parameters[^1].Type)));
        }
        else
        {
            var target = LowerPlace(operation);
            RequireWritable(target, operation);
            Guard(target, operation, isItself: false, value);
            var type = TypeOf(operation);
            before = Evaluate(type, _symbols.IsShared(type) ? new MirRvalue.Share(target) : new MirRvalue.Use(new MirOperand.Copy(target)), SpanOf(operation));
            var after = compute(before);
            EndGuards(mark);
            result = ResultOf(assignment, after);
            var stored = StoredPlace(target, operation);
            Store(stored, Fit(Stored(after, type), type, TypeOf(stored) ?? type, operation), SpanOf(operation));
        }

        EndTemporaries(mark);
        return (before, result);

        // The getter and the setter each get a share of a string.
        MirOperand ShareOf(MirOperand argument) => argument is MirOperand.Move { Source: var source } && _locals[source.Index].Type is var shared && _symbols.IsShared(shared)
            ? Evaluate(shared, new MirRvalue.Share(new Place(source)))
            : argument;

        // A new string goes into a place that can also have null.
        MirOperand Stored(MirOperand text, MirType type) =>
            text is MirOperand.Move { Source: var source } && _locals[source.Index].Type is { IsCounted: true } actual ? Fit(text, actual, type, operation) : text;
    }

    private MirOperand LowerObjectCreation(IObjectCreationOperation creation)
    {
        var constructor = creation.Constructor ?? throw Unexpected("a creation without a constructor");
        var type = TypeOf(creation);
        MirOperand created;
        if (_symbols.HasBody(constructor))
        {
            created = LowerCall(creation, constructor, instance: null, creation.Arguments)!;
        }
        else if (type.IsOwner)
        {
            // Every field can start as zero or null; otherwise there would be a constructor that reports the missing value.
            var fields = _symbols.Classes[type.Class.Index].Fields.Select(f => MirOperand.DefaultOf(f.Type));
            created = Evaluate(type, new MirRvalue.Construct(type.Class, [.. fields]));
        }
        else
        {
            created = MirOperand.DefaultOf(type);
        }

        if (creation.Initializer is not { } initializer)
        {
            return created;
        }

        return LowerInitializer(created, type, initializer);
    }

    /// <param name="created">A new object or struct, or a copy of one.</param>
    private MirOperand LowerInitializer(MirOperand created, MirType type, IObjectOrCollectionInitializerOperation initializer)
    {
        var outer = _initialized;
        _initialized = new Place(ToLocal(created, type));
        foreach (var item in initializer.Initializers)
        {
            LowerExpression(item); // An assignment, or a call of Add.
        }

        var result = Read(_initialized, type);
        _initialized = outer;
        return result;
    }

    private MirOperand LowerArrayCreation(IArrayCreationOperation creation)
    {
        var type = TypeOf(creation);
        if (type.Element == MirType.String && !(_isOfLibrary && creation.Initializer is null)) // The library gives every element a value, see ADR-0043.
        {
            return LowerTextArrayCreation(creation, type);
        }

        if (!_isOfLibrary && creation is { Initializer: null, DimensionSizes: [{ ConstantValue: not { HasValue: true, Value: 0 } }] } && SmallTypes.KindOf(SmallTypeOf(type.Element)) == TupleKind.Text)
        {
            var (what, name) = SmallTypes.WithoutValue(SmallTypeOf(type.Element));
            Report(
                DiagnosticCodes.MayBeNull,
                $"the {what}s in the elements of a new array are null; give the array all its elements, or declare the {what} as '{name}?' in the tuple",
                creation);
        }

        return LowerArray(type, LowerValue(creation.DimensionSizes[0]), creation.Initializer?.ElementValues ?? [], creation);
    }

    /// <param name="elements">The first ones. All others are zero or null.</param>
    private MirOperand LowerArray(MirType type, MirOperand length, ImmutableArray<IOperation> elements, IOperation creation)
    {
        var array = NewTemporary(type);
        Assign(array, new MirRvalue.AllocateArray(type.Element!, length), SpanOf(creation));
        var index = elements.IsEmpty ? default : NewTemporary(MirType.Int32);
        for (int i = 0; i < elements.Length; i++)
        {
            var value = LowerValue(elements[i], type.Element!);
            Assign(index, new MirRvalue.Use(MirOperand.ConstInt32(i)));

            // An object moves into an element, which is still null, see ADR-0026.
            _current.Statements.Add(_symbols.IsReleased(type.Element!)
                ? new MirStatement.Replace(array.Element(index.Root), value, SpanOf(elements[i]))
                : new MirStatement.Assign(array.Element(index.Root), new MirRvalue.Use(value), SpanOf(elements[i])));
        }

        return Read(array, type);
    }

    /// <summary>Strings that cannot be null have no value to start with, so every element must have one, see ADR-0027.</summary>
    private MirOperand LowerTextArrayCreation(IArrayCreationOperation creation, MirType type)
    {
        if (creation is { Initializer: null, DimensionSizes: [var length] } && length.ConstantValue is not { HasValue: true, Value: 0 })
        {
            Report(
                DiagnosticCodes.MayBeNull,
                "the elements of a new array are null; give the array all its strings, as in 'new string[] { a, b }', or use 'string?[]'",
                creation);
            _ = LowerValue(length);
            return Evaluate(type, new MirRvalue.NewArray(MirType.String, []), SpanOf(creation));
        }

        return LowerTextArray(type, creation.Initializer?.ElementValues ?? [], creation);
    }

    private MirOperand LowerTextArray(MirType type, ImmutableArray<IOperation> values, IOperation creation)
    {
        // In locals, because evaluating an element can end the block or change what an earlier one was read from.
        var elements = new List<LocalId>();
        foreach (var value in values)
        {
            elements.Add(ToLocal(LowerValue(value, MirType.String), MirType.String));
        }

        return Evaluate(type, new MirRvalue.NewArray(MirType.String, [.. elements.Select(e => new MirOperand.Move(e))]), SpanOf(creation));
    }

    private MirOperand LowerConditionalValue(IConditionalOperation conditional)
    {
        var type = TypeOf(conditional);
        if (type.IsOwner && _effects.Classify(conditional) is Handover.Lends or Handover.LendsShared)
        {
            _sink.Unsupported("a conditional expression that lends an object", conditional.Syntax.GetLocation());
            return Read(NewTemporary(type), type);
        }

        return Select(
            conditional.Condition,
            type,
            SpanOf(conditional),
            () => LowerValue(conditional.WhenTrue, type),
            () => LowerValue(conditional.WhenFalse ?? throw Unexpected("a conditional expression without a second value"), type));
    }

    /// <summary>The right side is only evaluated if the left one is null.</summary>
    private MirOperand LowerCoalesce(ICoalesceOperation coalesce)
    {
        var type = TypeOf(coalesce);
        var testedType = TypeOf(coalesce.Value);
        var tested = new Place(ToLocal(LowerValue(coalesce.Value), testedType, SpanOf(coalesce.Value)));
        var result = NewTemporary(type);
        var whenNull = NewBlock();
        var whenPresent = NewBlock();
        var join = NewBlock();
        var isNull = testedType.IsNullable ? Evaluate(MirType.Bool, new MirRvalue.IsNull(tested), SpanOf(coalesce.Value))
            : IsNullable(testedType) ? Not(new MirOperand.Copy(HasValue(tested))) // For a type parameter that stands for it.
            : new MirOperand.ConstBool(false);
        Terminate(new MirTerminator.CondBranch(isNull, whenNull.Id, whenPresent.Id));

        _current = whenNull;
        EndIfReleased(tested);
        Assign(result, new MirRvalue.Use(LowerValue(coalesce.WhenNull, type)), SpanOf(coalesce.WhenNull));
        GoTo(join);

        _current = whenPresent;
        Assign(result, new MirRvalue.Use(Fit(Read(tested, testedType), testedType, type, coalesce.Value)), SpanOf(coalesce.Value));
        GoTo(join);

        _current = join;
        return Read(result, type);
    }

    private MirOperand LowerShortCircuitValue(IOperation condition) =>
        Select(condition, MirType.Bool, span: null, () => new MirOperand.ConstBool(true), () => new MirOperand.ConstBool(false));

    private MirOperand Select(IOperation condition, MirType type, SourceSpan? span, Func<MirOperand> lowerWhenTrue, Func<MirOperand> lowerWhenFalse)
    {
        var result = NewTemporary(type);
        var whenTrue = NewBlock();
        var whenFalse = NewBlock();
        var join = NewBlock();
        LowerCondition(condition, whenTrue.Id, whenFalse.Id);

        _current = whenTrue;
        Assign(result, new MirRvalue.Use(lowerWhenTrue()), span);
        GoTo(join);

        _current = whenFalse;
        Assign(result, new MirRvalue.Use(lowerWhenFalse()), span);
        GoTo(join);

        _current = join;
        return Read(result, type);
    }

    private MirOperand LowerUnary(IUnaryOperation unary)
    {
        if (unary.OperatorMethod is { } method)
        {
            return CallOperator(unary, method, unary.Operand);
        }

        var type = TypeOf(unary);
        var operand = LowerValue(unary.Operand);
        return unary.OperatorKind switch
        {
            UnaryOperatorKind.Plus => operand,
            UnaryOperatorKind.Minus => Evaluate(
                type,
                new MirRvalue.Unary(type.IsInteger && IsChecked(unary) ? MirUnaryOperator.NegateChecked : MirUnaryOperator.Negate, operand),
                SpanOf(unary)),
            UnaryOperatorKind.BitwiseNegation => Evaluate(type, new MirRvalue.Unary(MirUnaryOperator.Complement, operand)),
            UnaryOperatorKind.Not => Evaluate(type, new MirRvalue.Unary(MirUnaryOperator.Not, operand)),
            _ => throw Unexpected($"unary operator {unary.OperatorKind}"),
        };
    }

    /// <summary>The type in which C# calculates with a single value of a type.</summary>
    private static MirType Promote(MirType type) => type is { IsInteger: true, Bits: < 32 } ? MirType.Int32 : type;

    /// <param name="source">What converts, if it can lose something.</param>
    private MirOperand ConvertTo(MirOperand value, MirType from, MirType to, IOperation? source = null)
    {
        // C# leaves the result open if a floating-point number is out of the range of the integer. .NET 11 gives the
        // nearest value of the integer type itself, also for types smaller than int, and zero for NaN, which is what
        // the conversion of MIR does (ADR-0008). .NET 9 and 10 went through int and kept its lowest bits.
        return from == to ? value
            : Evaluate(to, new MirRvalue.Convert(value, to, source is not null && IsChecked(source) && CanOverflow(from, to)), source is null ? null : SpanOf(source));
    }

    /// <summary>Whether an integer of one type may not fit into the other, or a number at all.</summary>
    private static bool CanOverflow(MirType from, MirType to) => to.IsInteger
        && (from.IsFloating || (from.IsSigned ? !to.IsSigned || to.Bits < from.Bits : to.Bits - (to.IsSigned ? 1 : 0) < from.Bits));

    /// <summary>
    /// Whether C# checks the operation for overflow: the nearest <c>checked</c> or <c>unchecked</c> around it decides, see ADR-0046.
    /// </summary>
    /// <remarks>
    /// Roslyn does not say it for a shift with an assignment, whose result C# checks when it goes back into a small type, so the syntax
    /// decides. An implicit conversion has the syntax of its operand: in <c>checked { long r = unchecked(i + 1); }</c>, that is inside of
    /// the <c>unchecked</c> and the conversion is not. Only Roslyn knows that.
    /// </remarks>
    private static bool IsChecked(IOperation operation)
    {
        if (operation is IConversionOperation { IsImplicit: true } conversion)
        {
            return conversion.IsChecked;
        }

        bool isChecked = operation.Syntax.Ancestors().FirstOrDefault(n => n is CheckedExpressionSyntax or CheckedStatementSyntax)
            is { RawKind: (int)SyntaxKind.CheckedExpression or (int)SyntaxKind.CheckedStatement };
        bool isKnown = operation is IBinaryOperation { IsChecked: true } or IUnaryOperation { IsChecked: true } or IConversionOperation { IsChecked: true }
            or ICompoundAssignmentOperation { IsChecked: true } or IIncrementOrDecrementOperation { IsChecked: true };
        return isChecked || !isKnown ? isChecked : throw Unexpected("a checked operation without 'checked'");
    }

    private static MirBinaryOperator OperatorOf(IOperation operation, BinaryOperatorKind kind, MirType type) => ToMirOperator(kind) switch
    {
        MirBinaryOperator.Add when type.IsInteger && IsChecked(operation) => MirBinaryOperator.AddChecked,
        MirBinaryOperator.Subtract when type.IsInteger && IsChecked(operation) => MirBinaryOperator.SubtractChecked,
        MirBinaryOperator.Multiply when type.IsInteger && IsChecked(operation) => MirBinaryOperator.MultiplyChecked,
        var plain => plain,
    };

    private static MirBinaryOperator ToMirOperator(BinaryOperatorKind kind) => kind switch
    {
        BinaryOperatorKind.Add => MirBinaryOperator.Add,
        BinaryOperatorKind.Subtract => MirBinaryOperator.Subtract,
        BinaryOperatorKind.Multiply => MirBinaryOperator.Multiply,
        BinaryOperatorKind.Divide => MirBinaryOperator.Divide,
        BinaryOperatorKind.Remainder => MirBinaryOperator.Remainder,
        BinaryOperatorKind.And => MirBinaryOperator.And,
        BinaryOperatorKind.Or => MirBinaryOperator.Or,
        BinaryOperatorKind.ExclusiveOr => MirBinaryOperator.Xor,
        BinaryOperatorKind.LeftShift => MirBinaryOperator.ShiftLeft,
        BinaryOperatorKind.RightShift => MirBinaryOperator.ShiftRight,
        BinaryOperatorKind.UnsignedRightShift => MirBinaryOperator.UnsignedShiftRight,
        BinaryOperatorKind.Equals => MirBinaryOperator.Equal,
        BinaryOperatorKind.NotEquals => MirBinaryOperator.NotEqual,
        BinaryOperatorKind.LessThan => MirBinaryOperator.LessThan,
        BinaryOperatorKind.LessThanOrEqual => MirBinaryOperator.LessThanOrEqual,
        BinaryOperatorKind.GreaterThan => MirBinaryOperator.GreaterThan,
        BinaryOperatorKind.GreaterThanOrEqual => MirBinaryOperator.GreaterThanOrEqual,
        _ => throw Unexpected($"binary operator {kind}"),
    };
}

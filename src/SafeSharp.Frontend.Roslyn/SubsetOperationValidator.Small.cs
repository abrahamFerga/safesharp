using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Operations;

namespace SafeSharp.Frontend.Roslyn;

/// <summary>Tuples, deconstruction, nullable values and record structs, see ADR-0048.</summary>
internal sealed partial class SubsetOperationValidator
{
    /// <summary>Whether an operation belongs to them, and then why it is unsupported, or null.</summary>
    private static (bool IsKnown, string? Reason) RejectSmall(IOperation operation)
    {
        switch (operation)
        {
            case IExpressionStatementOperation { Operation: IDeconstructionAssignmentOperation }:
            case IExpressionStatementOperation { Operation: ICoalesceAssignmentOperation { Target.Type: var assigned } } when SmallTypes.IsNullable(assigned):
                return (true, null);

            case IExpressionStatementOperation { Operation: ICoalesceAssignmentOperation }:
                return (true, "'??=' for anything but a nullable value; use 'if'");

            case IDeconstructionAssignmentOperation deconstruction:
                return (true, deconstruction.Parent is not IExpressionStatementOperation ? "the value of a deconstruction; use a statement of its own" : RejectDeconstruction(deconstruction));

            case ITupleOperation or IDeclarationExpressionOperation { Expression: ITupleOperation }:
                return (true, null);

            case IDeclarationExpressionOperation { Expression: ILocalReferenceOperation { Local: var local }, Parent: ITupleOperation }:
                return (true, RejectLocal(local));

            case ILocalReferenceOperation { IsDeclaration: true, Local: var declared, Parent: ITupleOperation }:
                return (true, RejectLocal(declared));

            case IFieldReferenceOperation { Instance: not null } when SmallTypes.IsElement(operation):
                return (true, null);

            case IArgumentOperation { Parameter.RefKind: RefKind.Out, Value: var value } when SmallTypes.IsElement(value) && !SubsetTypes.HasDefault(value.Type) && !SubsetTypes.CanBeNull(value.Type):
                return (true, "an 'out' argument that is an element of a tuple and cannot be null; pass a variable, and assign it to the element");

            case ITupleBinaryOperation comparison:
                return (true, RejectComparison(comparison.LeftOperand, comparison.RightOperand));

            case IInvocationOperation { TargetMethod: var method, Instance.Type: var compared } when Comparisons.IsOfTuple(method):
                return (true, SubsetTypes.IsMoved(compared) || !(method.Name == "Equals" ? Comparisons.CanBeCompared(compared) : Comparisons.CanBeSorted(compared))
                    ? $"'{method.Name}' of the tuple '{compared!.ToDisplayString()}', because it contains something that cannot be compared here; compare the elements"
                    : null);

            case IObjectCreationOperation when SmallTypes.IsTuple(operation.Type):
                return (true, "'new' for a tuple; write '(a, b)'");

            case IWithOperation { Operand.Type: var type }:
                return (true, SubsetTypes.IsStruct(type) || SmallTypes.KindOf(type) != TupleKind.None ? null : $"'with' for a value of type '{type?.ToDisplayString()}'; it must be a struct or a tuple");

            case IBinaryOperation or IInvocationOperation when SmallTypes.FindEquality(operation) is { Left.Type: var record }:
                return (true, Comparisons.CanBeCompared(record) ? null
                    : $"comparison of values of the record struct '{ProgramSymbols.NameOf(record!)}', because it contains something other than numbers, bools, chars, enums, strings and structs of these; compare the members");

            case IInvocationOperation { TargetMethod: var method } when SmallTypes.IsGenerated(method):
                return (true, $"'{method.Name}' of the record struct '{ProgramSymbols.NameOf(method.ContainingType)}'; "
                    + (method.Name switch
                    {
                        "ToString" => "write a method that makes the text from the members",
                        "Deconstruct" => "write 'var (a, b) = value'",
                        "Equals" => "compare it with a value of the same type",
                        _ => "the number differs in each run of .NET",
                    }));

            case IConversionOperation { ConstantValue.HasValue: false, Operand: not IThrowOperation } conversion when SmallTypes.IsTupleOrNullable(conversion.Type) || SmallTypes.IsTupleOrNullable(conversion.Operand.Type):
                return (true, RejectConversion(conversion));

            // An object keeps its type if the names of the elements of a tuple in it change.
            case IConversionOperation { IsTryCast: false, OperatorMethod: null, Operand.Type: var before } conversion when SubsetTypes.IsOwner(before)
                && !SymbolEqualityComparer.Default.Equals(before, conversion.Type) && InstanceComparer.AreSame(before, conversion.Type):
                return (true, null);

            case ISwitchOperation { Value.Type: var chosen } when SmallTypes.IsNullable(chosen):
                return (true, $"'switch' for a value of type '{chosen!.ToDisplayString()}'; use 'if' and 'is', or 'is {{ }} x' and a switch for 'x'");

            case ISwitchExpressionOperation { Value.Type: var chosen } when SmallTypes.IsTupleOrNullable(chosen):
                return (true, $"'switch' for a value of type '{chosen!.ToDisplayString()}'; use 'if' and 'is', or a switch for its value");

            case IBinaryOperation { IsLifted: true, OperatorKind: BinaryOperatorKind.Equals or BinaryOperatorKind.NotEquals } binary
                when (RejectNegativeZero(binary.LeftOperand, binary.RightOperand.Type) ?? RejectNegativeZero(binary.RightOperand, binary.LeftOperand.Type)) is { } negative:
                return (true, negative);

            case IBinaryOperation { IsLifted: true } when NullTest.Find(operation) is not null:
                return (true, null);

            case IBinaryOperation { IsLifted: true } binary:
                return (true, binary is { OperatorMethod: null }
                    && AreOperands(binary.OperatorKind, SmallTypes.Underlying(binary.LeftOperand.Type), SmallTypes.Underlying(binary.RightOperand.Type), isCompound: false)
                        ? null
                        : $"binary operator '{binary.OperatorKind}' for nullable values in this form; test them for null, and use their values");

            case IUnaryOperation { IsLifted: true } unary:
                return (true, unary is { OperatorMethod: null, OperatorKind: UnaryOperatorKind.Minus or UnaryOperatorKind.Plus or UnaryOperatorKind.BitwiseNegation or UnaryOperatorKind.Not }
                    && SymbolEqualityComparer.Default.Equals(unary.Type, unary.Operand.Type)
                        ? null
                        : $"unary operator '{unary.OperatorKind}' for a nullable value in this form; test it for null, and use its value");

            case ICompoundAssignmentOperation { IsLifted: true } assignment when assignment.Target is not IPropertyReferenceOperation target || CanRepeatArguments(target):
                return (true, assignment is { OperatorMethod: null }
                    && !assignment.GetInConversion().IsUserDefined
                    && !assignment.GetOutConversion().IsUserDefined
                    && AreOperands(assignment.OperatorKind, SmallTypes.Underlying(assignment.Target.Type), SmallTypes.Underlying(assignment.Value.Type), isCompound: true)
                        ? null
                        : $"compound assignment '{assignment.OperatorKind}' for a nullable value in this form; test it for null, and use its value");

            case IIncrementOrDecrementOperation { IsLifted: true } increment when increment.Target is not IPropertyReferenceOperation changed || CanRepeatArguments(changed):
                return (true, increment is { OperatorMethod: null } && SubsetTypes.IsNumeric(SmallTypes.Underlying(increment.Target.Type))
                    ? null
                    : "increment or decrement of a nullable value in this form");

            case ICoalesceOperation { Value.Type: var optional } coalesce when SmallTypes.IsNullable(optional):
                return (true, CanAdapt(SmallTypes.Underlying(optional), coalesce.Type) ? null : $"'??' that gives a value of type '{coalesce.Type?.ToDisplayString()}'");

            case ICoalesceAssignmentOperation { Target: var place } when SmallTypes.IsNullable(place.Type):
                return (true, place is IPropertyReferenceOperation property && !CanRepeatArguments(property)
                    ? "'??=' of an indexer with an argument that is an object, an array or a reference"
                    : null);

            case IIsTypeOperation { ValueOperand.Type: var looked, TypeOperand: var wanted, IsNegated: false } when SmallTypes.IsNullable(looked):
                return (true, SymbolEqualityComparer.Default.Equals(wanted, SmallTypes.Underlying(looked)) ? null : "'is' with another type than that of the nullable value");

            case IIsPatternOperation { Value.Type: var tested } when SmallTypes.IsNullable(tested):
                return (true, null);

            case IPatternOperation pattern when SmallTypes.IsNullable(WholeOf(pattern).InputType) && WholeOf(pattern).Parent is IIsPatternOperation:
                return (true, RejectOfNullable(pattern, SmallTypes.Underlying(WholeOf(pattern).InputType)!));

            default:
                return (false, null);
        }
    }

    private static string? RejectOfNullable(IPatternOperation pattern, ITypeSymbol value) => pattern switch
    {
        IDiscardPatternOperation or INegatedPatternOperation or IBinaryPatternOperation => null,
        IConstantPatternOperation { Value: var constant } when NullTest.IsNull(constant) => null,
        IConstantPatternOperation or IRelationalPatternOperation when SubsetTypes.IsFloating(value) => "a pattern for a floating-point number; use 'is { } x' and compare 'x'",
        IConstantPatternOperation { Value: { ConstantValue.HasValue: true, Type: var type } } when SymbolEqualityComparer.Default.Equals(type, value) => null,
        IRelationalPatternOperation { Value: { ConstantValue.HasValue: true, Type: var type } } when SymbolEqualityComparer.Default.Equals(type, value) => null,
        ITypePatternOperation { MatchedType: var type } when SymbolEqualityComparer.Default.Equals(type, value) => null,
        IDeclarationPatternOperation { MatchedType: { } type, MatchesNull: false, DeclaredSymbol: null or ILocalSymbol } when SymbolEqualityComparer.Default.Equals(type, value) => null,
        IRecursivePatternOperation { MatchedType: var type, PropertySubpatterns.IsEmpty: true, DeconstructionSubpatterns.IsEmpty: true, DeconstructSymbol: null, DeclaredSymbol: null or ILocalSymbol }
            when SymbolEqualityComparer.Default.Equals(type, value) => null,
        _ => "this form of pattern for a nullable value",
    };

    private static string? RejectConversion(IConversionOperation conversion)
    {
        var kind = conversion.GetConversion();
        bool isTypeOnly = conversion.Operand is IConditionalOperation or ISwitchExpressionOperation or IDefaultValueOperation or IObjectCreationOperation
            && SymbolEqualityComparer.Default.Equals(conversion.Type, conversion.Operand.Type);
        return conversion is { IsTryCast: false, OperatorMethod: null } && !kind.IsUserDefined && (isTypeOnly || CanAdapt(conversion.Operand.Type, conversion.Type))
            ? null
            : $"conversion from '{conversion.Operand.Type?.ToDisplayString() ?? "null"}' to '{conversion.Type?.ToDisplayString()}'{InterfaceObjects.WayOut(conversion.Operand.Type, conversion.Type)}";
    }

    /// <summary>Whether SafeSharp can convert a value as C# does, which has a conversion between the two types.</summary>
    private static bool CanAdapt(ITypeSymbol? from, ITypeSymbol? to)
    {
        if (from is null || to is null)
        {
            return false;
        }

        if (SmallTypes.IsNullable(from) || SmallTypes.IsNullable(to))
        {
            return CanAdapt(SmallTypes.Underlying(from), SmallTypes.Underlying(to));
        }

        return SmallTypes.IsTuple(from) && SmallTypes.IsTuple(to)
            ? ((INamedTypeSymbol)from).TypeArguments is var parts && ((INamedTypeSymbol)to).TypeArguments is var wanted
                && parts.Length == wanted.Length && parts.Zip(wanted).All(p => CanAdapt(p.First, p.Second))
            : SymbolEqualityComparer.Default.Equals(from, to) || (IsConvertible(from) && IsConvertible(to));
    }

    /// <summary>The values are already converted to the same types, except for null.</summary>
    private static string? RejectComparison(IOperation left, IOperation right)
    {
        var (first, second) = (Deconstruction.TupleOf(left), Deconstruction.TupleOf(right));
        if (first is null && second is null)
        {
            return RejectNegativeZero(left, right.Type) ?? RejectNegativeZero(right, left.Type) ?? RejectComparison(TypeOf(left), TypeOf(right));
        }

        int count = (first ?? second)!.Elements.Length;
        return Enumerable.Range(0, count).Select(i => (first, second) switch
        {
            ({ } a, { } b) => RejectComparison(a.Elements[i], b.Elements[i]),
            ({ } a, null) => RejectElement(a.Elements[i], ElementOf(right, i)),
            var (_, b) => RejectElement(b!.Elements[i], ElementOf(left, i)),
        }).FirstOrDefault(r => r is not null);

        static ITypeSymbol? TypeOf(IOperation side) => NullTest.IsNull(side) ? null : side.Type;

        static ITypeSymbol? ElementOf(IOperation tuple, int index) => SmallTypes.Underlying(tuple.Type) is INamedTypeSymbol { TypeArguments: var types } && index < types.Length ? types[index] : null;

        static string? RejectElement(IOperation element, ITypeSymbol? other) => Deconstruction.TupleOf(element) is not { } nested ? RejectNegativeZero(element, other) ?? RejectComparison(TypeOf(element), other)
            : nested.Elements.Select((e, i) => RejectElement(e, SmallTypes.Underlying(other) is INamedTypeSymbol { TypeArguments: var types } && i < types.Length ? types[i] : null)).FirstOrDefault(r => r is not null);
    }

    /// <param name="left">Null for the constant null.</param>
    private static string? RejectComparison(ITypeSymbol? left, ITypeSymbol? right)
    {
        if (left is not null && right is not null && (IsNullableTuple(left) || IsNullableTuple(right)))
        {
            return RejectComparison(SmallTypes.Underlying(left), SmallTypes.Underlying(right));
        }

        if (left is null || right is null)
        {
            return (left ?? right) is not { } tested || SubsetTypes.IsString(tested) || SmallTypes.IsNullable(tested)
                ? null
                : $"comparison of {(tested.SpecialType == SpecialType.System_Object ? "an object" : $"a '{tested.ToDisplayString()}'")} with null in a tuple; compare it alone";
        }

        return (FindIncomparable(left) ?? FindIncomparable(right)) is { } wrong ? $"comparison of tuples with {(wrong.SpecialType == SpecialType.System_Object ? "an object" : $"an element of type '{wrong.ToDisplayString()}'")}; compare the elements"
            : !InstanceComparer.AreSame(left, right) ? "comparison of tuples of different types; convert one of them"
            : null;

        static bool IsNullableTuple(ITypeSymbol type) => SmallTypes.IsNullable(type) && SmallTypes.IsTuple(SmallTypes.Underlying(type));

        static ITypeSymbol? FindIncomparable(ITypeSymbol? type) => SmallTypes.IsTuple(SmallTypes.Underlying(type))
            ? ((INamedTypeSymbol)SmallTypes.Underlying(type)!).TypeArguments.Select(FindIncomparable).FirstOrDefault(t => t is not null)
            : SubsetTypes.IsScalar(SmallTypes.Underlying(type)) || SubsetTypes.IsString(type) ? null : type;
    }

    /// <summary>The official compiler leaves out the test for null in such a comparison, so null would be equal to the constant.</summary>
    private static string? RejectNegativeZero(IOperation value, ITypeSymbol? other) =>
        IsNegativeZero(value) && (SmallTypes.IsNullable(value.Type) || SmallTypes.IsNullable(other)) ? "comparison of a nullable number with the constant '-0.0'; write '0.0'" : null;

    private static bool IsNegativeZero(IOperation value) => value.ConstantValue is { HasValue: true, Value: var constant }
        ? constant is double and 0 and var number && double.IsNegative(number) || constant is float and 0 and var single && float.IsNegative(single)
        : value is IConversionOperation { OperatorMethod: null, Operand: var operand } && IsNegativeZero(operand);

    private static string? RejectDeconstruction(IDeconstructionAssignmentOperation operation)
    {
        var parts = Deconstruction.Of(operation);
        foreach (var part in parts.Leaves())
        {
            string? reason = part.Target switch
            {
                IDiscardOperation or ILocalReferenceOperation or IParameterReferenceOperation or IFieldReferenceOperation or IArrayElementReferenceOperation or IPropertyReferenceOperation => null,
                IInvocationOperation { TargetMethod.RefKind: RefKind.Ref } => null,
                _ => $"'{part.Target.Syntax}' as a target of a deconstruction",
            };
            if (reason is not null)
            {
                return reason;
            }
        }

        return parts.FindUnassigned() is { } unassigned
            ? $"'{unassigned.Syntax}' in a part of a deconstruction, because C# evaluates it before the part that gives it a value; assign it in a statement before"
            : RejectValue(parts);
    }

    /// <summary>Whether the parts of a value can be found and converted.</summary>
    private static string? RejectValue(Deconstruction whole)
    {
        if (whole.Method is { } method)
        {
            if (SmallTypes.IsGenerated(method))
            {
                if (method.Parameters.FirstOrDefault(p => SmallTypes.PositionalField(method.ContainingType, p.Name) is null) is { } replaced)
                {
                    return $"deconstruction of a record struct that declares '{replaced.Name}' itself; use its members";
                }
            }
            else if (SmallTypes.IsOfPair(method))
            {
                if (method.Parameters.FirstOrDefault(p => SubsetTypes.IsMoved(p.Type)) is not null)
                {
                    return "deconstruction of a pair with an object; use 'var (key, value)' for the whole dictionary";
                }
            }
            else if (method is not { IsStatic: false, IsExtensionMethod: false, IsGenericMethod: false } || !SubsetTypes.IsDeclaredHere(method))
            {
                return $"deconstruction with '{method.ToDisplayString()}'; it must be an instance method of the type that is not generic";
            }
            else if (method.ContainingType.TypeKind == TypeKind.Interface)
            {
                return $"deconstruction with '{method.ToDisplayString()}' of an interface; call the method with 'out' variables";
            }
            else if (method.Parameters.FirstOrDefault(p => !SubsetTypes.IsCopy(p.Type)) is { } given)
            {
                return $"deconstruction with '{method.ToDisplayString()}', because '{given.Name}' gets an object; call the method, or use a tuple";
            }
        }

        foreach (var part in whole.Parts)
        {
            if (part.Parts.IsEmpty)
            {
                if (part.HasUserConversion || !(part.Target is IDiscardOperation || part.Value is not null || CanAdapt(part.ValueType, part.Target.Type)))
                {
                    return $"conversion from '{part.ValueType?.ToDisplayString()}' to '{part.Target.Type?.ToDisplayString()}' in a deconstruction{(SubsetTypes.IsClassOfProgram(part.ValueType) && SubsetTypes.IsInterfaceOfObject(part.Target.Type)
                        ? "; use a variable of the class there, and assign it to one of the interface afterwards" : "")}";
                }
            }
            else if (RejectValue(part) is { } reason)
            {
                return reason;
            }
        }

        return null;
    }
}

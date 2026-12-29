using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;

namespace SafeSharp.Frontend.Roslyn;

/// <summary>The part of the semantic allowlist that is about spans, see ADR-0050.</summary>
internal static class SpanOperations
{
    /// <summary>Whether a method, accessor or property that the program declares can return a type.</summary>
    public static bool IsSupportedProperty(IPropertySymbol property) => SpanTypes.IsSpan(property.Type) && property is
    {
        IsAbstract: false,
        IsVirtual: false,
        IsOverride: false,
        IsExtern: false,
        IsPartialDefinition: false,
        RefKind: RefKind.None,
        SetMethod: null,
        GetMethod: not null,
        ExplicitInterfaceImplementations.IsEmpty: true,
    } && SubsetTypes.BackingField(property) is null;

    /// <summary>
    /// Decides about an operation that makes or uses a span. Its children are validated separately.
    /// </summary>
    /// <param name="reason">Why it is not supported, or null.</param>
    /// <returns>False if the rules for all other operations decide.</returns>
    public static bool Decide(IOperation operation, out string? reason)
    {
        reason = null;
        switch (operation)
        {
            case IPropertyReferenceOperation { Property: var property } when SpanTypes.HasForm(property.ContainingType):
                reason = RejectType(property.ContainingType)
                    ?? (property is { Name: "Length" or "IsEmpty" or "Empty" } or { IsIndexer: true, Parameters: [{ Type.SpecialType: SpecialType.System_Int32 }] }
                        ? null
                        : $"property '{property.ToDisplayString()}'");
                return true;

            case IPropertyReferenceOperation { Property: { IsStatic: true } property } when SpanTypes.HasForm(property.Type):
                reason = SubsetTypes.IsDeclaredHere(property) ? RejectType(property.Type) : $"property '{property.ToDisplayString()}'";
                return true;

            case IArgumentOperation argument when IsMissingComparer(argument):
                return true;

            case IInvocationOperation { TargetMethod: var method } call when SpanTypes.Find(method) is { } known:
                reason = RejectCall(call, method, known);
                return true;

            case IForEachLoopOperation { Collection.Type: var type } loop when SpanTypes.HasForm(type):
                reason = RejectType(type!) ?? RejectLoop(loop, SpanTypes.ElementOf(type!));
                return true;

            case IBinaryOperation { LeftOperand.Type: var left, RightOperand.Type: var right, OperatorMethod: var used }
                when (SpanTypes.HasForm(left) || SpanTypes.HasForm(right)) && (used is null || !SubsetTypes.IsDeclaredHere(used)):
                reason = "an operator for spans; use 'SequenceEqual' to compare their elements";
                return true;

            case IArgumentOperation { Parameter.RefKind: RefKind.Out, Value: var half, Parent: IInvocationOperation { TargetMethod: var split } } when SpanTypes.Find(split) == SpanMethod.Split:
                reason = half is IDiscardOperation or IDeclarationExpressionOperation { Expression: ILocalReferenceOperation }
                    or ILocalReferenceOperation { Local.RefKind: RefKind.None } or IParameterReferenceOperation { Parameter.RefKind: RefKind.None }
                        ? null
                        : "this argument for a half of a span; use a variable";
                return true;

            case IDeclarationExpressionOperation { Parent: IArgumentOperation } or ILocalReferenceOperation { IsDeclaration: true } when SpanTypes.HasForm(operation.Type):
                reason = RejectType(operation.Type!);
                return true;
        }

        if (!SpanTypes.HasForm(operation.Type))
        {
            // The syntax is allowed for spans only.
            reason = operation is IConversionOperation { Operand: ICollectionExpressionOperation } ? "C# syntax 'CollectionExpression'" : null;
            return reason is not null;
        }

        switch (operation)
        {
            case var _ when RejectType(operation.Type!) is { } wrong:
                reason = wrong;
                return true;

            case ILocalReferenceOperation or IParameterReferenceOperation or IDiscardOperation or IInvocationOperation or IPropertyReferenceOperation:
                return false;

            case IConditionalOperation { IsRef: false } or IDefaultValueOperation or IUtf8StringOperation:
                return true;

            case ISimpleAssignmentOperation assignment:
                reason = assignment is { IsRef: false, Parent: IExpressionStatementOperation, Target: ILocalReferenceOperation or IParameterReferenceOperation or IDiscardOperation }
                    ? null
                    : "this form of assignment of a span; use a statement that assigns to a variable";
                return true;

            case ICollectionExpressionOperation { Elements: var elements }:
                reason = elements.Any(e => e is ISpreadOperation) ? "'..' in a collection expression for a span; fill an array in a loop" : null;
                return true;

            case IObjectCreationOperation { Constructor.Parameters: var parameters, Initializer: null }:
                reason = parameters is [] or [{ Type: IArrayTypeSymbol }, ..] ? null : "this form of creating a span; make one of an array, with 'AsSpan'";
                return true;

            case IConversionOperation { Operand: var operand }:
                reason = NullTest.IsNull(operand) ? "null as a span; write 'default'"
                    : operand.Type is IArrayTypeSymbol or { SpecialType: SpecialType.System_String } || SpanTypes.HasForm(operand.Type) ? null
                    : $"conversion from '{operand.Type?.ToDisplayString() ?? "null"}' to '{operation.Type!.ToDisplayString()}'";
                return true;

            case var _ when SpanTypes.IsStackAllocation(operation):
                reason = operation.ChildOperations.First().ConstantValue is { HasValue: true, Value: >= 0 and <= SpanTypes.MaxStackElements }
                    ? null
                    : $"'stackalloc' with a size that is not a constant of at most {SpanTypes.MaxStackElements}; use 'new', which can have any size";
                return true;

            default:
                reason = $"operation '{operation.Kind}' with a span as its value; use 'if' and assign to a variable";
                return true;
        }
    }

    private static bool IsComparer(IArgumentOperation argument) =>
        argument is { Parameter.Ordinal: 2, Parent: IInvocationOperation { TargetMethod: var method } } && SpanTypes.Find(method) == SpanMethod.Library;

    /// <summary>Whether an argument is a comparer that the source leaves out. Its value is null.</summary>
    public static bool IsMissingComparer(IArgumentOperation argument) => argument.ArgumentKind == ArgumentKind.DefaultValue && IsComparer(argument);

    private static string? RejectType(ITypeSymbol span) => SpanTypes.IsSpan(span) ? null
        : $"type '{span.ToDisplayString()}'{SpanTypes.ReasonOf(span)}";

    private static string? RejectCall(IInvocationOperation call, IMethodSymbol method, SpanMethod known)
    {
        var element = SpanTypes.HasForm(method.ContainingType) ? SpanTypes.ElementOf(method.ContainingType) : method.TypeArguments.FirstOrDefault();
        if (element is not null && !SubsetTypes.HasDefault(element) && !SubsetTypes.IsString(element))
        {
            return $"'{method.Name}' for elements of type '{element.ToDisplayString()}'{SpanTypes.ReasonOfElement(element)}";
        }

        if (call.Arguments.Where((a, i) => a.Parameter?.Ordinal != i).Any())
        {
            return $"named arguments of '{method.Name}' in another order";
        }

        // C# takes the methods with a comparer for elements without IEquatable<T>, such as enums. Without an argument, .NET uses the same
        // comparison as a collection.
        if (call.Arguments.Any(a => IsComparer(a) && !IsMissingComparer(a)))
        {
            return $"a comparer for '{method.Name}'; leave it out, or compare the elements in a loop";
        }

        if (method is { Name: "Sort", TypeArguments.Length: > 1 })
        {
            return "a comparer for 'Sort'; leave it out, or give 'Sort' a comparison, as in 'Sort((a, b) => a.Age - b.Age)'";
        }

        bool isText = SubsetTypes.IsString(element) && !SubsetTypes.CanBeNull(element);
        return (known, method.Name) switch
        {
            (SpanMethod.ToText, _) when element!.SpecialType != SpecialType.System_Char => "'ToString' of a span with elements other than characters",
            (SpanMethod.Library, "ToArray") when isText => "'ToArray' for strings, because a new array has null in every element; use 'string?'",
            (SpanMethod.Library, "Clear") when isText => "'Clear' for strings, because every element would be null; use 'Fill(\"\")' or 'string?'",
            (SpanMethod.Library, "SequenceEqual" or "IndexOf" or "Contains") when !Comparisons.CanBeCompared(element) =>
                $"'{method.Name}', because the elements are not numbers, bools, chars, enums, strings, structs of these, or of a type with 'IEquatable<T>'; compare them in a loop",
            (SpanMethod.Library, "Sort") when method.Parameters.Length == 1 && !Comparisons.CanBeSorted(element) =>
                "'Sort', because the elements are not numbers, bools, chars, enums, strings, tuples of these or of a type with 'IComparable<T>'; give 'Sort' a comparison, as in 'Sort((a, b) => a.Age - b.Age)'",
            _ => null,
        };
    }

    private static string? RejectLoop(IForEachLoopOperation loop, ITypeSymbol element) =>
        !loop.IsAsynchronous && LoopSource.Of(loop).Parts is { } parts ? SubsetOperationValidator.RejectLoopParts(parts)
        : loop.IsAsynchronous || loop.LoopControlVariable is not IVariableDeclaratorOperation { Symbol: var variable } ? "this form of foreach over a span"
        : SymbolEqualityComparer.Default.Equals(variable.Type, element) ? null
        : $"a foreach variable of type '{variable.Type.ToDisplayString()}' for elements of type '{element.ToDisplayString()}'; C# would convert each element";
}

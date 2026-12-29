using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Operations;

namespace SafeSharp.Frontend.Roslyn;

/// <summary>
/// <c>(a[i], a[j]) = (a[j], a[i])</c> for the objects of an array or list, see ADR-0048. Neither object leaves the collection for the
/// program, so it can be done although an element cannot be moved out, also if both are the same element.
/// </summary>
/// <param name="Collection">The array or list.</param>
internal sealed record ElementSwap(IOperation Collection, IOperation First, IOperation Second)
{
    public static ElementSwap? Find(IDeconstructionAssignmentOperation operation)
    {
        if (operation is not { Target: ITupleOperation { Elements: [var first, var second] } }
            || Deconstruction.TupleOf(operation.Value) is not { Elements: [var firstValue, var secondValue] }
            || !SyntaxFactory.AreEquivalent(first.Syntax, secondValue.Syntax)
            || !SyntaxFactory.AreEquivalent(second.Syntax, firstValue.Syntax)
            || ElementOf(first) is not var (collection, index)
            || ElementOf(second) is not var (other, otherIndex)
            || !SyntaxFactory.AreEquivalent(collection.Syntax, other.Syntax))
        {
            return null;
        }

        return IsRepeatable(collection) && IsRepeatable(index) && IsRepeatable(otherIndex) ? new ElementSwap(collection, index, otherIndex) : null;
    }

    private static (IOperation Collection, IOperation Index)? ElementOf(IOperation place) => place switch
    {
        IArrayElementReferenceOperation { ArrayReference: var array, Indices: [{ Type.SpecialType: SpecialType.System_Int32 } index] } => (array, index),
        IPropertyReferenceOperation { Property.IsIndexer: true, Instance: { } list, Arguments: [{ Value: var index }] } when StandardLibrary.FindClass(list.Type) is { Name: "List" } => (list, index),
        _ => null,
    };

    /// <summary>Whether it makes no difference how often and when an expression is evaluated, as long as nothing else happens.</summary>
    private static bool IsRepeatable(IOperation operation) => operation switch
    {
        { ConstantValue.HasValue: true } or ILocalReferenceOperation or IParameterReferenceOperation or IInstanceReferenceOperation => true,
        IFieldReferenceOperation { Instance: { } container } => IsRepeatable(container),
        IPropertyReferenceOperation { Property: { Name: "Length" or "Count", ContainingType: var type }, Instance: { } counted } =>
            (counted.Type is IArrayTypeSymbol || StandardLibrary.FindClass(type) is not null) && IsRepeatable(counted),
        IBinaryOperation { OperatorKind: BinaryOperatorKind.Add or BinaryOperatorKind.Subtract or BinaryOperatorKind.Multiply, OperatorMethod: null, IsLifted: false } binary =>
            IsRepeatable(binary.LeftOperand) && IsRepeatable(binary.RightOperand),
        _ => false,
    };
}

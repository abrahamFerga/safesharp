using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;

namespace SafeSharp.Frontend.Roslyn;

/// <summary>
/// <c>==</c> or <c>!=</c> between two shared objects of the same class: whether they are the same object, see ADR-0054. The official
/// compiler compares the references as objects.
/// </summary>
internal readonly record struct SharedComparison(IOperation Left, IOperation Right)
{
    /// <summary>A comparison with null is a <see cref="NullTest"/> instead.</summary>
    public static SharedComparison? Find(IOperation operation) =>
        operation is IBinaryOperation { OperatorMethod: null, OperatorKind: BinaryOperatorKind.Equals or BinaryOperatorKind.NotEquals } binary
            && Compared(binary.LeftOperand) is { } left
            && Compared(binary.RightOperand) is { } right
            && SymbolEqualityComparer.Default.Equals(left.Type, right.Type)
                ? new SharedComparison(left, right)
                : null;

    private static IOperation? Compared(IOperation operand)
    {
        var value = operand is IConversionOperation { IsImplicit: true, OperatorMethod: null, Type.SpecialType: SpecialType.System_Object, Operand: var converted } ? converted : operand;
        return SubsetTypes.IsSharedObject(value.Type) && !NullTest.IsNull(value) ? value : null;
    }
}

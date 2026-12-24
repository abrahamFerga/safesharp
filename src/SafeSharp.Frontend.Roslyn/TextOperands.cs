using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;

namespace SafeSharp.Frontend.Roslyn;

/// <summary>The operands of <c>+</c> and <c>+=</c> where the result is a string, see ADR-0027.</summary>
internal static class TextOperands
{
    /// <summary>
    /// The official compiler converts an operand that is not a string to <c>object</c>. Here, the operand itself takes the place
    /// of this conversion. Null for every other operation.
    /// </summary>
    public static IOperation[]? Find(IOperation operation) => operation switch
    {
        IBinaryOperation { OperatorKind: BinaryOperatorKind.Add } sum when IsOfStrings(sum.OperatorMethod, sum.Type) =>
            [WithoutConversion(sum.LeftOperand), WithoutConversion(sum.RightOperand)],
        ICompoundAssignmentOperation { OperatorKind: BinaryOperatorKind.Add } sum when IsOfStrings(sum.OperatorMethod, sum.Type) =>
            [sum.Target, WithoutConversion(sum.Value)],
        _ => null,
    };

    private static bool IsOfStrings(IMethodSymbol? @operator, ITypeSymbol? result) =>
        SubsetTypes.IsString(result) && @operator is null or { ContainingType.SpecialType: SpecialType.System_String };

    private static IOperation WithoutConversion(IOperation operand) =>
        operand is IConversionOperation { IsImplicit: true, OperatorMethod: null, Type.SpecialType: SpecialType.System_Object, Operand: var value } ? value : operand;
}

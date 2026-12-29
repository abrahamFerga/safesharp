using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Operations;

namespace SafeSharp.Frontend.Roslyn;

/// <summary>A comparison of an owner, a string or a nullable value with null that calls no operator of the program: C# lifts one for nullable values, and does not call it for null.</summary>
/// <param name="IsEqual">Whether the result is true for null.</param>
internal readonly record struct NullTest(IOperation Owner, bool IsEqual)
{
    /// <summary>Recognizes <c>x == null</c>, <c>x != null</c>, <c>x is null</c> and <c>x is not null</c>.</summary>
    public static NullTest? Find(IOperation operation) => operation switch
    {
        IBinaryOperation { OperatorKind: BinaryOperatorKind.Equals or BinaryOperatorKind.NotEquals } binary when binary.IsLifted || binary.OperatorMethod is null or { ContainingType.SpecialType: SpecialType.System_String } =>
            (IsNull(binary.RightOperand) ? Compared(binary.LeftOperand) : IsNull(binary.LeftOperand) ? Compared(binary.RightOperand) : null) is { } owner
                ? new NullTest(owner, binary.OperatorKind == BinaryOperatorKind.Equals)
                : null,
        IIsPatternOperation { Pattern: IConstantPatternOperation { Value: var value }, Value: var tested } when IsNull(value) && IsTested(tested.Type) =>
            new NullTest(tested, IsEqual: true),
        IIsPatternOperation { Pattern: INegatedPatternOperation { Pattern: IConstantPatternOperation { Value: var value } }, Value: var tested }
            when IsNull(value) && IsTested(tested.Type) => new NullTest(tested, IsEqual: false),
        _ => null,
    };

    public static bool IsNull(IOperation operation) => operation.ConstantValue is { HasValue: true, Value: null };

    /// <summary>
    /// Whether the source claims with <c>!</c> that a value is not null. The operation tree does not show this.
    /// </summary>
    public static bool IsAsserted(IOperation operation)
    {
        for (var node = operation.Syntax; node.Parent is ParenthesizedExpressionSyntax or PostfixUnaryExpressionSyntax; node = node.Parent)
        {
            if (node.Parent.IsKind(SyntaxKind.SuppressNullableWarningExpression))
            {
                return true;
            }
        }

        return false;
    }

    private static bool IsTested(ITypeSymbol? type) => SubsetTypes.IsOwner(type) || SubsetTypes.IsCounted(type) || SmallTypes.IsNullable(type);

    /// <summary>The official compiler compares references as objects, but it has an operator for strings.</summary>
    private static IOperation? Compared(IOperation operand) => SubsetTypes.IsString(operand.Type) || SmallTypes.IsNullable(operand.Type) ? operand
        : operand is IConversionOperation { IsImplicit: true, OperatorMethod: null, Type.SpecialType: SpecialType.System_Object, Operand: var owner }
            && (SubsetTypes.IsOwner(owner.Type) || SubsetTypes.IsSharedObject(owner.Type))
                ? owner
                : null;
}

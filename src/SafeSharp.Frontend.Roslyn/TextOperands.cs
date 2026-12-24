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

    /// <summary>
    /// The parts of an interpolated string, or of a sum of them, that the official compiler gives to a handler one by one, see
    /// ADR-0027. An interpolated string inside a hole is an ordinary string.
    /// </summary>
    public static IEnumerable<IOperation> PartsOf(IInterpolatedStringHandlerCreationOperation handler)
    {
        var pending = new Stack<IOperation>([handler.Content]);
        while (pending.TryPop(out var content))
        {
            switch (content)
            {
                case IInterpolatedStringAdditionOperation sum:
                    pending.Push(sum.Right);
                    pending.Push(sum.Left);
                    break;
                case IInterpolatedStringOperation text:
                    foreach (var part in text.Parts)
                    {
                        yield return part is IInterpolatedStringAppendOperation { AppendCall: IInvocationOperation { Arguments: [{ Value: var value }, ..] } }
                            ? WithoutConversion(value)
                            : throw new InvalidOperationException($"{part.Kind} in the text of a handler.");
                    }

                    break;
                default:
                    throw new InvalidOperationException($"{content.Kind} as the text of a handler.");
            }
        }
    }

    private static bool IsOfStrings(IMethodSymbol? @operator, ITypeSymbol? result) =>
        SubsetTypes.IsString(result) && @operator is null or { ContainingType.SpecialType: SpecialType.System_String };

    private static IOperation WithoutConversion(IOperation operand) =>
        operand is IConversionOperation { IsImplicit: true, OperatorMethod: null, Type.SpecialType: SpecialType.System_Object, Operand: var value } ? value : operand;
}

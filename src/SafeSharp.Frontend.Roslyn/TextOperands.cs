using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;

namespace SafeSharp.Frontend.Roslyn;

/// <summary>A value in a text, and how it is written there, see ADR-0043.</summary>
/// <param name="AlignmentClause">The least number of characters, negative for those that start at the left. Null for no clause.</param>
/// <param name="FormatClause">Null for no clause.</param>
internal readonly record struct TextPart(IOperation Value, IOperation? AlignmentClause = null, IOperation? FormatClause = null)
{
    /// <summary>The official compiler warns above it.</summary>
    private const int MaxAlignment = 32_767;

    public int Alignment => AlignmentClause?.ConstantValue.Value is int alignment ? alignment : 0;

    public string? Format => FormatClause?.ConstantValue.Value as string;

    /// <summary>Null is an empty text, whatever its type is.</summary>
    public string? Reject() =>
        !PlatformMethods.CanBeText(SmallTypes.Underlying(Value.Type)) && !NullTest.IsNull(Value) ? $"a value of type '{Value.Type?.ToDisplayString()}' in an interpolated string{(SpanTypes.HasForm(Value.Type) ? "; write its 'ToString()'" : "")}"
        : Alignment is < -MaxAlignment or > MaxAlignment ? $"an alignment of more than {MaxAlignment} characters"
        : FormatClause is null ? null
        : SmallTypes.Underlying(Value.Type) is var type && SubsetTypes.IsFloating(type) ? FloatFormats.Reject(type!, FormatClause)
        : IntegerFormat.Reject(type, FormatClause);
}

/// <summary>The formats of integers that the library implements, see ADR-0043.</summary>
internal static class IntegerFormat
{
    /// <param name="type">Of the value.</param>
    /// <param name="format">An expression.</param>
    public static string? Reject(ITypeSymbol? type, IOperation format) =>
        !SubsetTypes.IsInteger(type) || type?.SpecialType == SpecialType.System_Char ? $"a format for a value of type '{type?.ToDisplayString() ?? "null"}'; only numbers have one"
        : format.ConstantValue is not { HasValue: true, Value: var value } ? "a format that is not a constant; write it as a string literal"
        : IsSupported((string?)value ?? "") ? null
        : $"the format '{value}'; an integer can have 'D', 'X', 'x' and 'B', each also with the least number of digits, as in 'D3'";

    private static bool IsSupported(string format) => format is "" or "G" or "g"
        || (format[0] is 'D' or 'd' or 'X' or 'x' or 'B' or 'b' && format.Length <= 10 && format.Skip(1).All(char.IsAsciiDigit));
}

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
    public static IEnumerable<TextPart> PartsOf(IInterpolatedStringHandlerCreationOperation handler)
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
                        yield return part is IInterpolatedStringAppendOperation { AppendCall: IInvocationOperation { Arguments: [{ Value: var value }, ..] options } }
                            ? new TextPart(WithoutConversion(value), options.FirstOrDefault(IsGiven("alignment"))?.Value, options.FirstOrDefault(IsGiven("format"))?.Value)
                            : throw new InvalidOperationException($"{part.Kind} in the text of a handler.");
                    }

                    break;
                default:
                    throw new InvalidOperationException($"{content.Kind} as the text of a handler.");
            }
        }
    }

    /// <summary>The official compiler also adds the arguments that the source does not have.</summary>
    private static Func<IArgumentOperation, bool> IsGiven(string name) => a => a.ArgumentKind == ArgumentKind.Explicit && a.Parameter?.Name == name;

    private static bool IsOfStrings(IMethodSymbol? @operator, ITypeSymbol? result) =>
        SubsetTypes.IsString(result) && @operator is null or { ContainingType.SpecialType: SpecialType.System_String };

    private static IOperation WithoutConversion(IOperation operand) =>
        operand is IConversionOperation { IsImplicit: true, OperatorMethod: null, Type.SpecialType: SpecialType.System_Object, Operand: var value } ? value : operand;
}

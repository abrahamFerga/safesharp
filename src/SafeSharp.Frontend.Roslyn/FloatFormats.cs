using System.Globalization;
using Microsoft.CodeAnalysis;

namespace SafeSharp.Frontend.Roslyn;

/// <summary>The formats of floating-point numbers that a program can use, see ADR-0044. They are constants.</summary>
internal static class FloatFormats
{
    /// <summary>Each double has all its digits then; all further ones would be zero.</summary>
    public const int MaxDigits = 1_074;

    /// <summary>What <see cref="DigitsOf"/> returns for the text without a format.</summary>
    public const int Shortest = -1;

    /// <summary>The number of digits after the point, or null if the format is not supported.</summary>
    public static int? DigitsOf(string? format) => format switch
    {
        "G" or "R" => Shortest,
        "F" or "f" => 2, // Of the invariant culture.
        ['F' or 'f', .. var digits] when digits.Length <= 4 && digits.All(char.IsAsciiDigit) && int.Parse(digits, CultureInfo.InvariantCulture) is <= MaxDigits and var count => count,
        _ => null,
    };

    /// <summary>Why a format cannot be used, for a message, or null if it can.</summary>
    /// <param name="format">An expression.</param>
    public static string? Reject(ITypeSymbol type, IOperation format) => format.ConstantValue switch
    {
        { HasValue: false } => $"a format of '{type.ToDisplayString()}' that is not a constant; {WayOut}",
        { Value: string text } => DigitsOf(text) is null ? $"format '{text}' of '{type.ToDisplayString()}'; {WayOut}" : null,
        _ => $"the format 'null' of '{type.ToDisplayString()}'; {WayOut}",
    };

    private static readonly string WayOut = $"use 'F0' to 'F{MaxDigits}' for a number of digits after the point, or no format";

    /// <summary>Whether the method is <c>ToString(string)</c> of <c>double</c> or <c>float</c>.</summary>
    public static bool IsFormatting(IMethodSymbol method) => method is { Name: "ToString", Parameters: [{ Type.SpecialType: SpecialType.System_String }] }
        && SubsetTypes.IsFloating(method.ContainingType);
}

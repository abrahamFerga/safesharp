using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;

namespace SafeSharp.Frontend.Roslyn;

/// <summary>
/// The exceptions of <c>throw new X(...)</c>, see ADR-0046. No object is created, because no program can see one: there is no
/// <c>catch</c>. Only the text counts, so the list has exceptions whose constructors take nothing else.
/// </summary>
internal static class ThrownException
{
    private static readonly HashSet<string> Names =
    [
        "System.Exception",
        "System.ArgumentException",
        "System.ArgumentNullException",
        "System.ArgumentOutOfRangeException",
        "System.ArithmeticException",
        "System.DivideByZeroException",
        "System.FormatException",
        "System.IndexOutOfRangeException",
        "System.InvalidCastException",
        "System.InvalidOperationException",
        "System.NotImplementedException",
        "System.NotSupportedException",
        "System.NullReferenceException",
        "System.OverflowException",
        "System.TimeoutException",
        "System.UnauthorizedAccessException",
        "System.Collections.Generic.KeyNotFoundException",
        "System.Diagnostics.UnreachableException",
        "System.IO.EndOfStreamException",
        "System.IO.IOException",
        "System.IO.InvalidDataException",
    ];

    public static bool IsThrow(IOperation operation) => operation is IThrowOperation or IConversionOperation { IsImplicit: true, Operand: IThrowOperation };

    /// <summary>The exception that is created, or null if the statement is not supported.</summary>
    public static IObjectCreationOperation? Of(IThrowOperation @throw) => Reject(@throw) is null ? Creation(@throw) : null;

    /// <summary>Why the operation is not supported, without looking at its arguments, or null.</summary>
    public static string? Reject(IThrowOperation @throw)
    {
        const string wayOut = "; nothing can catch an exception, so write 'throw new InvalidOperationException(\"...\")' with a text";
        if (Creation(@throw) is not { Constructor: { } constructor } creation)
        {
            return $"'throw' with anything but a new exception{wayOut}";
        }

        if (constructor.ContainingAssembly is null or ISourceAssemblySymbol || !Names.Contains(constructor.ContainingType.ToDisplayString()))
        {
            return $"an exception of type '{constructor.ContainingType.ToDisplayString()}'{wayOut}";
        }

        return creation.Initializer is null && constructor.Parameters.All(p => p is { Name: "message" or "paramName", Type.SpecialType: SpecialType.System_String })
            ? null
            : $"an exception with anything but a message and the name of a parameter{wayOut}";
    }

    /// <summary>What .NET says without a message, if it says more than the name of the type.</summary>
    public static string? StandardMessage(INamedTypeSymbol type) => type.Name switch
    {
        "ArgumentNullException" => "Value cannot be null.",
        "ArgumentOutOfRangeException" => "Specified argument was out of the range of valid values.",
        "ArgumentException" => "Value does not fall within the expected range.",
        _ => null,
    };

    private static IObjectCreationOperation? Creation(IThrowOperation @throw)
    {
        var exception = @throw.Exception;
        while (exception is IConversionOperation { IsImplicit: true } conversion)
        {
            exception = conversion.Operand;
        }

        return exception as IObjectCreationOperation;
    }
}

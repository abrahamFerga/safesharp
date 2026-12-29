using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;

namespace SafeSharp.Frontend.Roslyn;

/// <summary>
/// The exceptions of <c>throw new X(...)</c>, see ADR-0046. No object is created, because no program can see one: there is no
/// <c>catch</c>. Only the text counts, so the list has exceptions whose constructors take nothing else.
/// </summary>
internal static class ThrownException
{
    /// <summary>With what .NET says in the invariant culture if the program gives no message. A test compares it with .NET.</summary>
    internal static readonly Dictionary<string, string> StandardMessages = new()
    {
        ["System.Exception"] = OfType("System.Exception"),
        ["System.ArgumentException"] = "Value does not fall within the expected range.",
        ["System.ArgumentNullException"] = "Value cannot be null.",
        ["System.ArgumentOutOfRangeException"] = "Specified argument was out of the range of valid values.",
        ["System.ArithmeticException"] = "Overflow or underflow in the arithmetic operation.",
        ["System.DivideByZeroException"] = "Attempted to divide by zero.",
        ["System.FormatException"] = "One of the identified items was in an invalid format.",
        ["System.IndexOutOfRangeException"] = "Index was outside the bounds of the array.",
        ["System.InvalidCastException"] = "Specified cast is not valid.",
        ["System.InvalidOperationException"] = "Operation is not valid due to the current state of the object.",
        ["System.NotImplementedException"] = "The method or operation is not implemented.",
        ["System.NotSupportedException"] = "Specified method is not supported.",
        ["System.NullReferenceException"] = "Object reference not set to an instance of an object.",
        ["System.OverflowException"] = "Arithmetic operation resulted in an overflow.",
        ["System.TimeoutException"] = "The operation has timed out.",
        ["System.UnauthorizedAccessException"] = "Attempted to perform an unauthorized operation.",
        ["System.Collections.Generic.KeyNotFoundException"] = "The given key was not present in the dictionary.",
        ["System.Diagnostics.UnreachableException"] = "The program executed an instruction that was thought to be unreachable.",
        ["System.IO.EndOfStreamException"] = "Attempted to read past the end of the stream.",
        ["System.IO.IOException"] = "I/O error occurred.",
        ["System.IO.InvalidDataException"] = "Found invalid data while decoding.",
    };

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

        if (constructor.ContainingAssembly is null or ISourceAssemblySymbol || !StandardMessages.ContainsKey(constructor.ContainingType.ToDisplayString()))
        {
            return $"an exception of type '{constructor.ContainingType.ToDisplayString()}'{wayOut}";
        }

        return creation.Initializer is null && constructor.Parameters.All(p => p is { Name: "message" or "paramName", Type.SpecialType: SpecialType.System_String })
            ? null
            : $"an exception with anything but a message and the name of a parameter{wayOut}";
    }

    /// <param name="hasMessage">Whether the constructor has a message, which is null. For most exceptions, that is the same as none.</param>
    public static string StandardMessage(INamedTypeSymbol type, bool hasMessage) => StandardMessage(type.ToDisplayString(), hasMessage);

    internal static string StandardMessage(string type, bool hasMessage) => hasMessage && type == "System.IO.IOException" ? OfType(type) : StandardMessages[type];

    private static string OfType(string type) => $"Exception of type '{type}' was thrown.";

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

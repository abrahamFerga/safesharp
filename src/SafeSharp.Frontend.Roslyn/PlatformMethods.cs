using Microsoft.CodeAnalysis;

namespace SafeSharp.Frontend.Roslyn;

internal enum PlatformMethod
{
    Write,
    WriteLine,
    Read,
    SquareRoot,

    /// <summary>Only for the library itself, see <see cref="StandardLibrary.FindFailure"/>.</summary>
    Fail,

    /// <summary>Only for the library itself, see <c>SafeSharp.Library.Values</c>.</summary>
    AreEqual,

    /// <inheritdoc cref="AreEqual"/>
    IsOwner,

    /// <inheritdoc cref="AreEqual"/>
    Hash,

    /// <inheritdoc cref="AreEqual"/>
    IsLess,
}

/// <summary>
/// The methods of .NET that the native runtime implements, see ADR-0011. Each is identified by its assembly, type, name
/// and exact signature, because another overload can behave differently.
/// </summary>
internal static class PlatformMethods
{
    public static bool IsVerified(IMethodSymbol method) => Find(method) is not null;

    public static PlatformMethod? Find(IMethodSymbol method) =>
        StandardLibrary.FindFailure(method) is not null ? PlatformMethod.Fail : StandardLibrary.FindIntrinsic(method) ?? (method.ContainingAssembly.Name, method.ContainingType.ToDisplayString(), method.Name) switch
        {
            ("System.Console", "System.Console", "Write") when method.Parameters is [{ Type: var type }] && IsWritable(type) => PlatformMethod.Write,
            ("System.Console", "System.Console", "WriteLine") when method.Parameters is [] => PlatformMethod.WriteLine,
            ("System.Console", "System.Console", "WriteLine") when method.Parameters is [{ Type: var type }] && IsWritable(type) => PlatformMethod.WriteLine,
            ("System.Console", "System.Console", "Read") when method.Parameters is [] => PlatformMethod.Read,
            ("System.Runtime", "System.Math", "Sqrt") when method.Parameters is [_] => PlatformMethod.SquareRoot,
            _ => null,
        };

    private static bool IsWritable(ITypeSymbol type) => type.SpecialType is
        SpecialType.System_Boolean or SpecialType.System_Char or SpecialType.System_String or SpecialType.System_Int32
        or SpecialType.System_UInt32 or SpecialType.System_Int64 or SpecialType.System_UInt64;
}

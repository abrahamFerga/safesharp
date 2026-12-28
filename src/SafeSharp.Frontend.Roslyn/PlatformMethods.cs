using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;

namespace SafeSharp.Frontend.Roslyn;

internal enum PlatformMethod
{
    Write,
    WriteLine,
    Read,
    SquareRoot,

    /// <summary><c>ToString()</c> of a string, number, char or bool. The members of strings are those of ADR-0027.</summary>
    ToText,
    AreTextsEqual,
    Concat,
    Substring,
    RepeatCharacter,
    TextOfElements,
    IsNullOrEmpty,

    /// <summary>Only for the library itself, see <see cref="StandardLibrary.FindFailure"/>.</summary>
    Fail,

    /// <summary>Only for the library itself, see <c>SafeSharp.Library.Input</c>.</summary>
    Peek,

    /// <summary>Only for the library itself, see <c>SafeSharp.Library.Values</c>.</summary>
    AreEqual,

    /// <summary>Only for the library itself, see <c>SafeSharp.Library.TextHash</c>.</summary>
    Seed,

    /// <inheritdoc cref="AreEqual"/>
    IsOwner,

    /// <inheritdoc cref="AreEqual"/>
    Hash,

    /// <inheritdoc cref="AreEqual"/>
    Compare,

    /// <inheritdoc cref="AreEqual"/>
    IsNull,

    /// <inheritdoc cref="AreEqual"/>
    HasOwnHash,

    /// <inheritdoc cref="AreEqual"/>
    IsNotANumber,

    /// <summary><c>CompareTo</c>, <c>Equals</c> or <c>GetHashCode</c> of a number, char, bool or string, see ADR-0052.</summary>
    MethodOfValue,

    /// <summary>Only for the library itself, see <c>SafeSharp.Library.Files</c>.</summary>
    OpenFile,

    /// <inheritdoc cref="OpenFile"/>
    ReadFile,

    /// <inheritdoc cref="OpenFile"/>
    WriteFile,

    /// <summary>Only for the library itself, see <c>SafeSharp.Library.Network</c>.</summary>
    Listen,

    /// <inheritdoc cref="Listen"/>
    LocalPort,

    /// <inheritdoc cref="Listen"/>
    Accept,

    /// <inheritdoc cref="Peek"/>
    LockInput,

    /// <inheritdoc cref="Peek"/>
    UnlockInput,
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
            ("System.Runtime", _, "ToString") when method.Parameters is [] && CanBeText(method.ContainingType) => PlatformMethod.ToText,
            ("System.Runtime", "string", _) => FindOfString(method) ?? FindOfValue(method),
            ("System.Runtime", _, "CompareTo" or "Equals" or "GetHashCode") => FindOfValue(method),
            _ => null,
        };

    /// <summary>The hash of a floating-point number needs its bits, so there is none.</summary>
    private static PlatformMethod? FindOfValue(IMethodSymbol method) =>
        method is { IsStatic: false, Name: "CompareTo" or "Equals" or "GetHashCode", ContainingType: var type }
            && (SubsetTypes.IsString(type) || (SubsetTypes.IsScalar(type) && !SubsetTypes.IsEnum(type)))
            && (method.Name == "GetHashCode" ? method.Parameters.IsEmpty && !SubsetTypes.IsFloating(type) : method.Parameters is [{ Type: var other }] && SymbolEqualityComparer.Default.Equals(other, type))
                ? PlatformMethod.MethodOfValue
                : null;

    private static PlatformMethod? FindOfString(IMethodSymbol method)
    {
        SpecialType[] types = [.. method.Parameters.Select(p => p.RefKind != RefKind.None ? SpecialType.None
            : p.Type is IArrayTypeSymbol { IsSZArray: true, ElementType.SpecialType: SpecialType.System_Char } ? SpecialType.System_Array
            : p.Type.SpecialType)];
        return (method.MethodKind, method.Name, method.IsStatic, types) switch
        {
            (MethodKind.Ordinary, "Equals", false, [SpecialType.System_String]) => PlatformMethod.AreTextsEqual,
            (MethodKind.Ordinary, "Equals", true, [SpecialType.System_String, SpecialType.System_String]) => PlatformMethod.AreTextsEqual,
            (MethodKind.Ordinary, "Concat", true, { Length: >= 2 and <= 4 }) when types.All(t => t == SpecialType.System_String) => PlatformMethod.Concat,
            (MethodKind.Ordinary, "IsNullOrEmpty", true, [SpecialType.System_String]) => PlatformMethod.IsNullOrEmpty,
            (MethodKind.Ordinary, "Substring", false, [SpecialType.System_Int32] or [SpecialType.System_Int32, SpecialType.System_Int32]) => PlatformMethod.Substring,
            (MethodKind.Constructor, _, _, [SpecialType.System_Char, SpecialType.System_Int32]) => PlatformMethod.RepeatCharacter,
            (MethodKind.Constructor, _, _, [SpecialType.System_Array] or [SpecialType.System_Array, SpecialType.System_Int32, SpecialType.System_Int32]) => PlatformMethod.TextOfElements,
            _ => null,
        };
    }

    /// <summary>
    /// Whether an argument is an array of characters from which .NET creates a string. It only reads the array and does not keep
    /// it, so the array is lent for the call and not moved, see ADR-0027.
    /// </summary>
    public static bool ReadsElements(IOperation argument) =>
        argument is IArgumentOperation { Parameter.Type.TypeKind: TypeKind.Array, Parent: IObjectCreationOperation { Constructor: { } constructor } }
            && constructor.ContainingType.SpecialType == SpecialType.System_String;

    /// <summary><c>string.Empty</c>, the only field of .NET that a program can use.</summary>
    public static bool IsEmptyText(IFieldSymbol field) => field is { Name: "Empty", ContainingType.SpecialType: SpecialType.System_String };

    public static bool IsLineEnd(IPropertySymbol property) => property is { Name: "NewLine", IsStatic: true, ContainingAssembly.Name: "System.Runtime" }
        && property.ContainingType.ToDisplayString() == "System.Environment";

    /// <summary>
    /// The types whose text is the same in every culture, except for the minus sign (ADR-0011). The library declares none.
    /// </summary>
    public static bool CanBeText(ITypeSymbol? type) =>
        SubsetTypes.IsInteger(type) || SubsetTypes.IsString(type) || type?.SpecialType == SpecialType.System_Boolean;

    /// <summary>
    /// Whether the result of a method of .NET depends on the culture of the machine, although its name and parameters do not say
    /// so. Other overloads with the same names compare the characters themselves.
    /// </summary>
    public static bool DependsOnCulture(ISymbol member) => member is IMethodSymbol { ContainingType.SpecialType: SpecialType.System_String } method
        && method.Name switch
        {
            "CompareTo" or "Compare" or "ToUpper" or "ToLower" => true,
            "StartsWith" or "EndsWith" or "IndexOf" or "LastIndexOf" => method.Parameters.FirstOrDefault()?.Type.SpecialType == SpecialType.System_String,
            _ => false,
        };

    private static bool IsWritable(ITypeSymbol type) => type.SpecialType is
        SpecialType.System_Boolean or SpecialType.System_Char or SpecialType.System_String or SpecialType.System_Int32
        or SpecialType.System_UInt32 or SpecialType.System_Int64 or SpecialType.System_UInt64;
}

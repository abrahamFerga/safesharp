using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;
using SafeSharp.IR;

namespace SafeSharp.Frontend.Roslyn;

internal enum PlatformMethod
{
    Write,
    WriteLine,
    Read,
    SquareRoot,

    /// <summary><c>ToString()</c> of a string, number, char or bool. The members of strings are those of ADR-0027.</summary>
    ToText,

    /// <summary><c>ToString(format)</c> of a floating-point number, see <see cref="FloatFormats"/>.</summary>
    ToFormattedText,
    AreTextsEqual,
    Concat,
    Substring,
    RepeatCharacter,
    TextOfElements,
    IsNullOrEmpty,

    /// <summary>The library looks at the characters, but only the compiler can tell that the string is there if the result is false.</summary>
    IsNullOrWhiteSpace,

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
    CodeOf,

    /// <inheritdoc cref="AreEqual"/>
    IsNullableValue,

    /// <inheritdoc cref="AreEqual"/>
    IsNotANumber,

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

    /// <inheritdoc cref="Listen"/>
    Connect,

    /// <inheritdoc cref="Listen"/>
    FinishWriting,

    /// <inheritdoc cref="Peek"/>
    LockInput,

    /// <inheritdoc cref="Peek"/>
    UnlockInput,

    /// <summary><c>Console.Error.Write</c>. The method is one of every <c>TextWriter</c>, so its receiver counts, see <see cref="PlatformMethods.StreamOf"/>.</summary>
    WriteError,

    /// <inheritdoc cref="WriteError"/>
    WriteErrorLine,

    /// <summary><c>Console.In.ReadToEnd</c>, likewise. The library implements it.</summary>
    ReadToEnd,

    /// <summary><c>Environment.GetEnvironmentVariable</c>. The library implements it, see ADR-0045.</summary>
    FindVariable,

    /// <summary><c>Environment.Exit</c>, see ADR-0045.</summary>
    Exit,

    /// <summary><c>Debug.Assert</c>, which the official compiler leaves out without the symbol DEBUG, see ADR-0046.</summary>
    Assert,

    /// <summary>Only for the library itself, see <c>SafeSharp.Library.Surroundings</c>.</summary>
    ArgumentCount,

    /// <inheritdoc cref="ArgumentCount"/>
    ArgumentUnit,

    /// <inheritdoc cref="ArgumentCount"/>
    VariableUnit,

    /// <inheritdoc cref="ArgumentCount"/>
    AreUnitsEqual,

    /// <inheritdoc cref="ArgumentCount"/>
    Timestamp,

    /// <inheritdoc cref="ArgumentCount"/>
    TimestampFrequency,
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
            ("System.Runtime", "System.IO.TextWriter", "Write") when method.Parameters is [{ Type: var type }] && IsWritable(type) => PlatformMethod.WriteError,
            ("System.Runtime", "System.IO.TextWriter", "WriteLine") when method.Parameters is [] => PlatformMethod.WriteErrorLine,
            ("System.Runtime", "System.IO.TextWriter", "WriteLine") when method.Parameters is [{ Type: var type }] && IsWritable(type) => PlatformMethod.WriteErrorLine,
            ("System.Runtime", "System.IO.TextReader", "ReadToEnd") when method.Parameters is [] => PlatformMethod.ReadToEnd,
            ("System.Runtime", "System.Environment", "GetEnvironmentVariable") when method.Parameters is [_] => PlatformMethod.FindVariable,
            ("System.Runtime", "System.Environment", "Exit") when method.Parameters is [_] => PlatformMethod.Exit,
            (_, "System.Diagnostics.Debug", "Assert") when IsAssert(method) => PlatformMethod.Assert,
            ("System.Runtime", "System.Math", "Sqrt") when method.Parameters is [_] => PlatformMethod.SquareRoot,
            ("System.Runtime", _, "ToString") when method.Parameters is [] && CanBeText(method.ContainingType) => PlatformMethod.ToText,
            ("System.Runtime", _, "ToString") when FloatFormats.IsFormatting(method) => PlatformMethod.ToFormattedText,
            ("System.Runtime", "string", _) => FindOfString(method),
            _ => null,
        };

    /// <summary>A condition, and up to two texts. The condition can have a handler, which only builds the text if it is false.</summary>
    private static bool IsAssert(IMethodSymbol method) => method.ContainingAssembly is not ISourceAssemblySymbol
        && method.Parameters is [{ Type.SpecialType: SpecialType.System_Boolean }, .. var texts]
        && texts.All(t => SubsetTypes.IsString(t.Type) || t.Type.Name == "AssertInterpolatedStringHandler");

    /// <summary>The property of <c>Console</c> on which a call must be, or null if the method is not one of a stream.</summary>
    public static string? StreamOf(IMethodSymbol method) => Find(method) switch
    {
        PlatformMethod.WriteError or PlatformMethod.WriteErrorLine => "Error",
        PlatformMethod.ReadToEnd => "In",
        _ => null,
    };

    /// <summary>Whether a call of a method of a stream is on the one that it must be on.</summary>
    public static bool IsOnStream(IInvocationOperation invocation) => StreamOf(invocation.TargetMethod) is { } name
        && invocation.Instance is IPropertyReferenceOperation { Property: { IsStatic: true, ContainingAssembly.Name: "System.Console", ContainingType.Name: "Console" } property }
        && property.Name == name;

    /// <summary>What a property or field of .NET that is a number of the system gives, see ADR-0045.</summary>
    public static MirSystemFunction? FindValue(ISymbol member) =>
        member is { IsStatic: true, ContainingAssembly: not (null or ISourceAssemblySymbol) } and (IPropertySymbol or IFieldSymbol)
            ? (member.ContainingType.ToDisplayString(), member.Name) switch
            {
                ("System.Environment", "TickCount64") => MirSystemFunction.TickCount,
                ("System.Environment", "ProcessorCount") => MirSystemFunction.ProcessorCount,
                ("System.Diagnostics.Stopwatch", "Frequency") => MirSystemFunction.TimestampFrequency,
                _ => null,
            }
            : null;

    private static PlatformMethod? FindOfString(IMethodSymbol method)
    {
        SpecialType[] types = [.. method.Parameters.Select(p => p.RefKind != RefKind.None ? SpecialType.None
            : p.Type is IArrayTypeSymbol { IsSZArray: true, ElementType.SpecialType: SpecialType.System_Char } || (SpanTypes.HasForm(p.Type) && SpanTypes.ElementOf(p.Type).SpecialType == SpecialType.System_Char) ? SpecialType.System_Array
            : p.Type.SpecialType)];
        return (method.MethodKind, method.Name, method.IsStatic, types) switch
        {
            (MethodKind.Ordinary, "Equals", false, [SpecialType.System_String]) => PlatformMethod.AreTextsEqual,
            (MethodKind.Ordinary, "Equals", true, [SpecialType.System_String, SpecialType.System_String]) => PlatformMethod.AreTextsEqual,
            (MethodKind.Ordinary, "Concat", true, { Length: >= 2 and <= 4 }) when types.All(t => t == SpecialType.System_String) => PlatformMethod.Concat,
            (MethodKind.Ordinary, "IsNullOrEmpty", true, [SpecialType.System_String]) => PlatformMethod.IsNullOrEmpty,
            (MethodKind.Ordinary, "IsNullOrWhiteSpace", true, [SpecialType.System_String]) => PlatformMethod.IsNullOrWhiteSpace,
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
    /// The types with a text. That of a number can depend on the culture in .NET; the reference is the invariant one (ADR-0031).
    /// </summary>
    public static bool CanBeText(ITypeSymbol? type) =>
        SubsetTypes.IsNumeric(type) || SubsetTypes.IsString(type) || type?.SpecialType == SpecialType.System_Boolean;

    private static bool IsWritable(ITypeSymbol type) => type.SpecialType is
        SpecialType.System_Boolean or SpecialType.System_Char or SpecialType.System_String or SpecialType.System_Int32
        or SpecialType.System_UInt32 or SpecialType.System_Int64 or SpecialType.System_UInt64
        or SpecialType.System_Single or SpecialType.System_Double;
}

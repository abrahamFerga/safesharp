using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Operations;

namespace SafeSharp.Frontend.Roslyn;

/// <summary>What the compiler does for a method that works on spans, see ADR-0050.</summary>
internal enum SpanMethod
{
    /// <summary>Of an array or string.</summary>
    AsSpan,
    Slice,

    /// <summary><c>Spans.Split</c> of SafeSharp.Core.</summary>
    Split,

    /// <summary><c>ToString()</c> of a span of characters.</summary>
    ToText,

    /// <summary>A method of the same name in <c>SafeSharp.Library.SpanMembers</c>.</summary>
    Library,
}

/// <summary>
/// <c>Span&lt;T&gt;</c> and <c>ReadOnlySpan&lt;T&gt;</c>. They are not values of the subset, but references to several elements, so
/// <see cref="SubsetTypes"/> does not know them.
/// </summary>
internal static class SpanTypes
{
    /// <summary>More would come from the heap in a well-written program of .NET as well.</summary>
    public const int MaxStackElements = 16_384;

    /// <summary>Whether a type is a span, whatever its elements are.</summary>
    public static bool HasForm(ITypeSymbol? type) => type is INamedTypeSymbol
    {
        Name: "Span" or "ReadOnlySpan",
        TypeKind: TypeKind.Struct,
        TypeArguments.Length: 1,
        ContainingAssembly: not ISourceAssemblySymbol,
    } && IsInSystem(type);

    /// <summary>Whether a type is a span with elements that are supported.</summary>
    public static bool IsSpan(ITypeSymbol? type) => HasForm(type) && IsElement(ElementOf(type!));

    /// <summary>Whether its elements can be changed through a span.</summary>
    public static bool IsExclusive(ITypeSymbol span) => span.Name == "Span";

    public static ITypeSymbol ElementOf(ITypeSymbol span) => ((INamedTypeSymbol)span).TypeArguments[0];

    /// <summary>What a span needs, for a message about one that is not supported in its place.</summary>
    public static string ReasonOf(ITypeSymbol span) =>
        IsSpan(span) ? "; a span is only a local, a parameter without 'ref', 'in' and 'out', or a result, so return the new span instead of changing one by reference"
        : ElementOf(span) is ITypeParameterSymbol parameter ? $"; the elements of a span must be values or strings, so write 'where {parameter.Name} : unmanaged'"
        : "; the elements of a span must be values or strings, so use the array or collection itself with 'in' or 'ref'";

    private static bool IsElement(ITypeSymbol type) => SubsetTypes.HasDefault(type) || SubsetTypes.IsString(type);

    private static bool IsInSystem(ISymbol symbol) => symbol.ContainingNamespace is { Name: "System", ContainingNamespace.IsGlobalNamespace: true };

    /// <summary>What a method of .NET or SafeSharp.Core does with spans, by its exact signature. Null if it is not supported.</summary>
    public static SpanMethod? Find(IMethodSymbol? called)
    {
        if ((called?.ReducedFrom ?? called)?.OriginalDefinition is not { MethodKind: MethodKind.Ordinary, ContainingAssembly: not ISourceAssemblySymbol } method)
        {
            return null;
        }

        string parameters = string.Join(",", method.Parameters.Select(p => (p.RefKind, p.Type) switch
        {
            (RefKind.Out, var type) when HasForm(type) => "out span",
            (not RefKind.None, _) => "?",
            (_, var type) when HasForm(type) => "span",
            (_, IArrayTypeSymbol { ElementType: ITypeParameterSymbol }) => "array",
            (_, ITypeParameterSymbol) => "value",
            (_, { SpecialType: SpecialType.System_String }) => "string",
            (_, { SpecialType: SpecialType.System_Int32 }) => "int",
            _ => "?",
        }));
        return HasForm(method.ContainingType)
            ? (method.Name, parameters) switch
            {
                ("Slice", "int" or "int,int") => SpanMethod.Slice,
                ("ToString", "") => SpanMethod.ToText,
                ("CopyTo" or "TryCopyTo", "span") or ("Fill", "value") or ("Clear" or "ToArray", "") => SpanMethod.Library,
                _ => null,
            }
            : method.ContainingType.Name == "MemoryExtensions" && IsInSystem(method.ContainingType) ? (method.Name, parameters) switch
            {
                ("AsSpan", "array" or "array,int" or "array,int,int" or "string" or "string,int" or "string,int,int") => SpanMethod.AsSpan,
                ("CopyTo", "array,span") or ("SequenceEqual", "span,span") or ("IndexOf" or "Contains", "span,value") => SpanMethod.Library,
                _ => null,
            }
            : method.ContainingAssembly.Name == "SafeSharp.Core" && method.ContainingType.Name == "Spans" && (method.Name, parameters) is ("Split", "span,int,out span,out span") ? SpanMethod.Split
            : null;
    }

    /// <summary>The operation tree of the official compiler has no kind for it. Its children are the size and the elements.</summary>
    public static bool IsStackAllocation(IOperation operation) =>
        operation.Kind == OperationKind.None && operation.Syntax is StackAllocArrayCreationExpressionSyntax or ImplicitStackAllocArrayCreationExpressionSyntax;

    /// <summary>Whether an expression chooses an array or string of which C# then makes a <c>ReadOnlySpan</c>. Then each way borrows its own.</summary>
    public static bool IsConditionalSource(IOperation operation) => operation is IConditionalOperation { WhenFalse: not null, Parent: var parent } conditional
        && (parent is IConditionalOperation ? IsConditionalSource(parent) : parent is not null && FindBorrow(parent) is { IsExclusive: false } && parent is IConversionOperation { Operand: var source } && source == conditional);

    /// <summary>
    /// The array or string of which an operation makes a span, or null. It is borrowed and not moved, although C# writes it like an
    /// argument or a value.
    /// </summary>
    /// <param name="operation">A conversion or an argument.</param>
    public static (IOperation Source, bool IsExclusive)? FindBorrow(IOperation operation) => operation switch
    {
        IConversionOperation { Operand: { Type: IArrayTypeSymbol or { SpecialType: SpecialType.System_String } } source, Type: { } span } when HasForm(span) => (source, IsExclusive(span)),
        IArgumentOperation { Parameter.Ordinal: 0, Value: { Type: IArrayTypeSymbol or { SpecialType: SpecialType.System_String } } source } argument => argument.Parent switch
        {
            IInvocationOperation { TargetMethod: var method } call when Find(method) is not null => (source, HasForm(call.Type) && IsExclusive(call.Type!)),
            IObjectCreationOperation { Type: { } span } when HasForm(span) => (source, IsExclusive(span)),
            _ => null,
        },
        _ => null,
    };
}

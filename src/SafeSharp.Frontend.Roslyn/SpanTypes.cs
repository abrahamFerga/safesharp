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
        : $"{ReasonOfElement(ElementOf(span))}, {(SmallTypes.KindOf(ElementOf(span)) == TupleKind.Text ? "or" : "so")} use the array or collection itself with 'in' or 'ref'";

    /// <summary>What a type of elements that is not supported lacks.</summary>
    public static string ReasonOfElement(ITypeSymbol element) =>
        SmallTypes.KindOf(element) == TupleKind.Text ? "; the elements of a span need a default, so write 'string?' in the tuple" : "; the elements of a span must be values or strings";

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
            (_, INamedTypeSymbol { Name: "IEqualityComparer", Arity: 1 }) => "comparer",
            (_, INamedTypeSymbol { Name: "Comparison", Arity: 1 }) => "comparison",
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
                ("CopyTo", "array,span") or ("SequenceEqual", "span,span" or "span,span,comparer") or ("IndexOf" or "Contains", "span,value" or "span,value,comparer") or ("Sort", "span" or "span,comparison" or "span,value") => SpanMethod.Library,
                _ => null,
            }
            : method.ContainingAssembly.Name == "SafeSharp.Core" && method.ContainingType.Name == "Spans" && (method.Name, parameters) is ("Split", "span,int,out span,out span") ? SpanMethod.Split
            : null;
    }

    /// <summary>The operation tree of the official compiler has no kind for it. Its children are the size and the elements.</summary>
    public static bool IsStackAllocation(IOperation operation) =>
        operation.Kind == OperationKind.None && operation.Syntax is StackAllocArrayCreationExpressionSyntax or ImplicitStackAllocArrayCreationExpressionSyntax;

    /// <summary>
    /// Whether a span only serves to read: it becomes a <c>ReadOnlySpan</c> at once, also after more slices, or a member or loop reads it. Then
    /// a shared loan is enough, although <c>AsSpan</c> of an array and <c>Slice</c> have the type <c>Span</c>.
    /// </summary>
    /// <param name="span">An expression that makes a span.</param>
    public static bool IsOnlyRead(IOperation span) => span.Parent switch
    {
        IConversionOperation { Type: { } type } conversion when HasForm(type) => !IsExclusive(type) || IsOnlyRead(conversion),
        IInvocationOperation { TargetMethod: var method } call when call.Instance == span => Find(method) switch
        {
            SpanMethod.Slice => IsOnlyRead(call),
            SpanMethod.ToText => true,
            SpanMethod.Library => method.Name is "ToArray" or "CopyTo" or "TryCopyTo",
            _ => false,
        },
        IArgumentOperation { Parameter.Ordinal: 0, Parent: IInvocationOperation { TargetMethod: var method } } => Find(method) == SpanMethod.Library && method.Name is "SequenceEqual" or "IndexOf" or "Contains",
        IPropertyReferenceOperation { Property.IsIndexer: false } => true,
        IConditionalOperation conditional when conditional.Condition != span => IsOnlyRead(conditional),
        IForEachLoopOperation { LoopControlVariable: not IVariableDeclaratorOperation { Symbol.RefKind: RefKind.Ref } } loop => loop.Collection == span,
        _ => false,
    };

    /// <summary>Whether an expression needs an exclusive loan of what its span refers to.</summary>
    public static bool NeedsExclusive(IOperation span) => IsExclusive(span.Type!) && !IsOnlyRead(span);

    /// <summary>
    /// Whether a span is made of this array or string, and whether its loan is exclusive. Null if not. The array is borrowed and not moved,
    /// although C# writes it like an argument or a value. Each way of a conditional expression borrows its own.
    /// </summary>
    public static bool? FindLoan(IOperation source) => source.Type is not (IArrayTypeSymbol or { SpecialType: SpecialType.System_String }) ? null : source.Parent switch
    {
        IConditionalOperation conditional when conditional.Condition != source => FindLoan(conditional),
        IConversionOperation { Type: { } type } conversion when HasForm(type) => NeedsExclusive(conversion),
        IArgumentOperation { Parameter.Ordinal: 0, Parent: IInvocationOperation { TargetMethod: var method } call } when Find(method) is not null => HasForm(call.Type) && NeedsExclusive(call),
        IArgumentOperation { Parameter.Ordinal: 0, Parent: IObjectCreationOperation { Type: { } type } created } when HasForm(type) => NeedsExclusive(created),
        _ => null,
    };

    /// <summary>What to write in place of a method for spans that is not supported.</summary>
    public static string WayOut(IMethodSymbol method) => method is not { ContainingType: { Name: "MemoryExtensions", ContainingNamespace: { Name: "System", ContainingNamespace.IsGlobalNamespace: true } } } ? ""
        : method.Name switch
        {
            "StartsWith" => "; compare the first elements, as in 'span.Length >= other.Length && span.Slice(0, other.Length).SequenceEqual(other)'",
            "EndsWith" => "; compare the last elements, as in 'span.Length >= other.Length && span.Slice(span.Length - other.Length).SequenceEqual(other)'",
            "Reverse" => "; exchange the elements in a loop",
            "Equals" or "CompareTo" or "IsWhiteSpace" or "Split" or "Trim" or "TrimStart" or "TrimEnd" => "; use the method of 'string' on 'ToString()' of the span",
            _ => "; write a loop",
        };
}

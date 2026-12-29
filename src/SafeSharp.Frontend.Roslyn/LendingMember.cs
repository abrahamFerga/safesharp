using System.Collections.Frozen;
using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Operations;

namespace SafeSharp.Frontend.Roslyn;

/// <summary>
/// A method of .NET that gets an array or a list, uses it only during the call and does not say so: an ordinary parameter by value would
/// take it. The compiler lends it to a method of the library that has a parameter with <c>in</c> or <c>ref</c> instead, see ADR-0043.
/// </summary>
internal sealed class LendingMember
{
    /// <summary>What the elements of the array must be.</summary>
    private enum Elements
    {
        /// <summary>The method copies them, which nothing can do with objects.</summary>
        Copied,
        Compared,
        Sorted,

        /// <summary>The method replaces them with their default value.</summary>
        Cleared,
        Text,
    }

    /// <summary>By the identifier of the method without the type that it returns: the implementation, and how each of its parameters gets its argument.</summary>
    private static readonly FrozenDictionary<string, LendingMember> All = new Dictionary<string, LendingMember>
    {
        ["M:System.Array.Sort``1(``0[])"] = new("Arrays", "Sort", Elements.Sorted, [RefKind.Ref]),
        ["M:System.Array.Sort``1(``0[],System.Collections.Generic.IComparer{``0})"] = new("Arrays", "Sort", Elements.Sorted, [RefKind.Ref, RefKind.None]) { HasComparer = true },
        ["M:System.Array.Reverse``1(``0[])"] = new("Arrays", "Reverse", Elements.Copied, [RefKind.Ref]),
        ["M:System.Array.Fill``1(``0[],``0)"] = new("Arrays", "Fill", Elements.Copied, [RefKind.Ref, RefKind.None]),
        ["M:System.Array.IndexOf``1(``0[],``0)"] = new("Arrays", "IndexOf", Elements.Compared, [RefKind.In, RefKind.None]),
        ["M:System.Array.LastIndexOf``1(``0[],``0)"] = new("Arrays", "LastIndexOf", Elements.Compared, [RefKind.In, RefKind.None]),
        ["M:System.Array.Clear(System.Array)"] = new("Arrays", "Clear", Elements.Cleared, [RefKind.Ref]),
        ["M:System.Array.Copy(System.Array,System.Array,System.Int32)"] =
            new("Arrays", "CopyStart", Elements.Copied, [RefKind.In, RefKind.Ref, RefKind.None]) { IsCopy = true },
        ["M:System.Array.Copy(System.Array,System.Int32,System.Array,System.Int32,System.Int32)"] =
            new("Arrays", "Copy", Elements.Copied, [RefKind.In, RefKind.None, RefKind.Ref, RefKind.None, RefKind.None]) { IsCopy = true },
        ["M:System.String.Join(System.String,System.String[])"] = new("Pieces", "Join", Elements.Text, [RefKind.None, RefKind.In]),
        ["M:System.String.Join(System.Char,System.String[])"] = new("Pieces", "JoinChar", Elements.Text, [RefKind.None, RefKind.In]),
        ["M:System.String.Join(System.String,System.Collections.Generic.IEnumerable{System.String})"] = new("Pieces", "Join", Elements.Text, [RefKind.None, RefKind.In]),
        ["M:System.String.Join``1(System.Char,System.Collections.Generic.IEnumerable{``0})"] = new("Pieces", "JoinChar", Elements.Text, [RefKind.None, RefKind.In]),
        ["M:System.String.Join``1(System.String,System.Collections.Generic.IEnumerable{``0})"] = new("Pieces", "Join", Elements.Text, [RefKind.None, RefKind.In]),
        ["M:System.String.Concat(System.String[])"] = new("Pieces", "Concat", Elements.Text, [RefKind.In]),
        ["M:System.String.Concat(System.Collections.Generic.IEnumerable{System.String})"] = new("Pieces", "Concat", Elements.Text, [RefKind.In]),
    }.ToFrozenDictionary();

    private readonly string _type;
    private readonly string _name;
    private readonly Elements _elements;

    private LendingMember(string type, string name, Elements elements, ImmutableArray<RefKind> parameters)
    {
        _type = type;
        _name = name;
        _elements = elements;
        Parameters = parameters;
    }

    /// <summary>How each parameter gets its argument: by value, or lent for reading or for changes.</summary>
    public ImmutableArray<RefKind> Parameters { get; }

    /// <summary>Whether both arrays can be the same one.</summary>
    public bool IsCopy { get; private init; }

    /// <summary>Whether the last argument says how to compare. Only <c>StringComparer.Ordinal</c> is possible, which the compiler leaves out.</summary>
    public bool HasComparer { get; private init; }

    public static LendingMember? Find(IMethodSymbol method) =>
        method is { IsStatic: true, ContainingType.SpecialType: SpecialType.System_Array or SpecialType.System_String, ContainingAssembly: not ISourceAssemblySymbol }
            && DocumentationCommentId.CreateDeclarationId(method.OriginalDefinition) is { } id
                ? All.GetValueOrDefault(id.Split('~')[0])
                : null;

    /// <summary>How an argument is lent, or none if it is not an argument of such a method or a value.</summary>
    /// <param name="argument">Also of any other kind of operation.</param>
    public static RefKind KindOf(IOperation? argument) =>
        argument is IArgumentOperation { Parameter: { Ordinal: var position }, Parent: IInvocationOperation { TargetMethod: var method } } && Find(method) is { } found
            ? found.Parameters[position]
            : RefKind.None;

    /// <summary>The array or list itself. The official compiler converts it to <c>Array</c> or <c>IEnumerable&lt;string&gt;</c>.</summary>
    public static IOperation LentBy(IArgumentOperation argument)
    {
        var value = argument.Value;
        while (value is IConversionOperation { IsImplicit: true, OperatorMethod: null, Operand: { Type: not null } operand })
        {
            value = operand;
        }

        return value;
    }

    /// <summary>Whether two expressions name the same variable or field, so that both are the same array.</summary>
    public static bool IsSame(IOperation? a, IOperation? b) => (a, b) switch
    {
        (IInstanceReferenceOperation, IInstanceReferenceOperation) => true,
        (ILocalReferenceOperation { Local: var first }, ILocalReferenceOperation { Local: var second }) => SymbolEqualityComparer.Default.Equals(first, second),
        (IParameterReferenceOperation { Parameter: var first }, IParameterReferenceOperation { Parameter: var second }) => SymbolEqualityComparer.Default.Equals(first, second),
        (IFieldReferenceOperation first, IFieldReferenceOperation second) =>
            SymbolEqualityComparer.Default.Equals(first.Field, second.Field) && IsSame(first.Instance, second.Instance),
        _ => false,
    };

    /// <summary>The arguments in the order of the parameters, or null if the call has another form.</summary>
    private static IArgumentOperation[]? ArgumentsOf(IInvocationOperation call) =>
        call.Arguments.All(a => a.ArgumentKind == ArgumentKind.Explicit) ? [.. call.Arguments.OrderBy(a => a.Parameter!.Ordinal)] : null;

    /// <summary>Why the arguments are not supported, or null. Whether their types are is checked where they are.</summary>
    public string? Reject(IInvocationOperation call)
    {
        string name = call.TargetMethod.OriginalDefinition.ToDisplayString();
        if (ArgumentsOf(call) is not { } arguments)
        {
            return $"'{name}' with the elements as arguments; pass an array";
        }

        if (HasComparer && !Comparisons.IsOrdinal(arguments[^1]))
        {
            return $"'{name}' with another comparer than 'StringComparer.Ordinal', which is only for strings";
        }

        ITypeSymbol? copied = null;
        for (int i = 0; i < arguments.Length; i++)
        {
            if (Parameters[i] == RefKind.None)
            {
                continue;
            }

            var lent = LentBy(arguments[i]).Type;
            if (_elements == Elements.Text)
            {
                bool isList = lent is INamedTypeSymbol { TypeArguments: [var item] } && StandardLibrary.FindClass(lent)?.Name == "List" && SubsetTypes.IsString(item);
                if (!isList && !(lent is IArrayTypeSymbol { IsSZArray: true, ElementType: var text } && SubsetTypes.IsString(text)))
                {
                    return $"'{name}' for a value of type '{lent?.ToDisplayString() ?? "null"}'; it must be an array or List of strings";
                }

                continue;
            }

            if (lent is not IArrayTypeSymbol { IsSZArray: true, ElementType: var element })
            {
                return $"'{name}' for a value of type '{lent?.ToDisplayString() ?? "null"}'; it must be an array";
            }

            if (RejectElement(element) is { } reason)
            {
                return $"'{name}' for elements of type '{element.ToDisplayString()}'; {reason}";
            }

            if (copied is not null && !SymbolEqualityComparer.IncludeNullability.Equals(copied, element))
            {
                return $"'{name}' from elements of type '{copied.ToDisplayString()}' to elements of type '{element.ToDisplayString()}'; they must have the same type";
            }

            copied = element;
        }

        return null;
    }

    private string? RejectElement(ITypeSymbol element) =>
        _elements == Elements.Sorted && SubsetTypes.IsOwner(element) && Comparisons.HasOwn(element, Comparisons.Order) ? SubsetTypes.CanBeNull(element) ? null
            : $"sorting leaves places empty for a while; use '{element.ToDisplayString()}?[]' or a 'List<{element.ToDisplayString()}>'"
        : !SubsetTypes.IsCopy(element) && !SubsetTypes.IsString(element) ? "it would copy or compare objects; only values and strings can be the elements"
        : _elements switch
        {
            Elements.Compared when !Comparisons.CanBeCompared(element) => "they must be numbers, bools, chars, enums, strings, structs of these, or of a type with 'IEquatable<T>'",
            Elements.Sorted when !Comparisons.CanBeSorted(element) => "they must be numbers, bools, chars, enums, strings, tuples of these or of a type with 'IComparable<T>'",
            Elements.Cleared when !SubsetTypes.HasDefault(element) && !SubsetTypes.CanBeNull(element) => "they would be null; use 'string?[]'",
            _ => null,
        };

    /// <summary>The method of the library for this argument.</summary>
    /// <param name="type">Of the array or list, not a type parameter. If there are two arrays, both have the same type.</param>
    /// <param name="isWithin">Whether it copies within one array. The method then has no parameter for the source.</param>
    public IMethodSymbol ImplementationFor(ITypeSymbol type, bool isWithin)
    {
        if (_elements == Elements.Text)
        {
            bool isArray = type is IArrayTypeSymbol;
            var item = isArray ? ((IArrayTypeSymbol)type).ElementType : ((INamedTypeSymbol)type).TypeArguments[0];
            return StandardLibrary.FindInternal(_type, $"{_name}{(SubsetTypes.CanBeNull(item) ? "" : "Present")}{(isArray ? "" : "List")}");
        }

        var element = ((IArrayTypeSymbol)type).ElementType;
        string kind = isWithin ? "Within" : _elements == Elements.Sorted && SubsetTypes.IsString(element) && !SubsetTypes.CanBeNull(element) ? "Present" : "";
        return ProgramSymbols.Construct(StandardLibrary.FindInternal(_type, $"{_name}{kind}"), [element]);
    }
}

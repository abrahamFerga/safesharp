using Microsoft.CodeAnalysis;

namespace SafeSharp.Frontend.Roslyn;

/// <summary>
/// Compares types and methods as instances of generic code, see ADR-0021. Type arguments that can be null are different
/// from those that cannot, also inside other type arguments: <c>List&lt;Person&gt;</c> and <c>List&lt;Person?&gt;</c> are
/// two types. <see cref="SymbolEqualityComparer.Default"/> ignores this. Whether a type itself can be null makes no
/// difference.
/// </summary>
internal sealed class InstanceComparer : IEqualityComparer<ITypeSymbol>, IEqualityComparer<IMethodSymbol>
{
    public static readonly InstanceComparer Instance = new();

    private InstanceComparer()
    {
    }

    public bool Equals(ITypeSymbol? x, ITypeSymbol? y) => AreSame(x, y) && HaveSameNulls(x, y);

    public bool Equals(IMethodSymbol? x, IMethodSymbol? y) => AreSame(x, y)
        && (x is null || y is null || (HaveSameNulls(x.ContainingType, y.ContainingType) && HaveSameNulls(x.TypeArguments, y.TypeArguments)));

    public int GetHashCode(ITypeSymbol type) => SymbolEqualityComparer.Default.GetHashCode(type);

    public int GetHashCode(IMethodSymbol method) => SymbolEqualityComparer.Default.GetHashCode(method);

    /// <summary>The names of the elements of a tuple make no other type, see ADR-0048. For the comparer of symbols they do.</summary>
    public static bool AreSame(ITypeSymbol? x, ITypeSymbol? y) => SymbolEqualityComparer.Default.Equals(x, y) || (x, y) switch
    {
        (INamedTypeSymbol { IsGenericType: true, ContainingType: null } a, INamedTypeSymbol { IsGenericType: true } b) =>
            SymbolEqualityComparer.Default.Equals(a.OriginalDefinition, b.OriginalDefinition) && AreSame(a.TypeArguments, b.TypeArguments),
        (IArrayTypeSymbol { IsSZArray: true } a, IArrayTypeSymbol { IsSZArray: true } b) => AreSame(a.ElementType, b.ElementType),
        _ => false,
    };

    private static bool AreSame(IMethodSymbol? x, IMethodSymbol? y) => SymbolEqualityComparer.Default.Equals(x, y)
        || (x is not null && y is not null && SymbolEqualityComparer.Default.Equals(x.OriginalDefinition, y.OriginalDefinition)
            && AreSame(x.ContainingType, y.ContainingType) && AreSame(x.TypeArguments, y.TypeArguments));

    private static bool AreSame(IReadOnlyList<ITypeSymbol> x, IReadOnlyList<ITypeSymbol> y) => x.Zip(y).All(p => AreSame(p.First, p.Second));

    /// <summary>
    /// Whether the same types inside two types can be null. The two are equal otherwise, and so is everything inside them.
    /// Comparing the parts with <see cref="Equals(ITypeSymbol, ITypeSymbol)"/> would look at the innermost one once for each level.
    /// </summary>
    private static bool HaveSameNulls(ITypeSymbol? x, ITypeSymbol? y) => (x, y) switch
    {
        (INamedTypeSymbol { IsGenericType: true } a, INamedTypeSymbol b) => HaveSameNulls(a.TypeArguments, b.TypeArguments),
        (IArrayTypeSymbol a, IArrayTypeSymbol b) => IsSameArgument(a.ElementType, b.ElementType),
        _ => true,
    };

    private static bool HaveSameNulls(IReadOnlyList<ITypeSymbol> x, IReadOnlyList<ITypeSymbol> y) => x.Zip(y).All(p => IsSameArgument(p.First, p.Second));

    /// <summary>For a value, the official compiler sometimes says that it can be null: as T? where T is int. That means nothing.</summary>
    private static bool IsSameArgument(ITypeSymbol x, ITypeSymbol y) => HaveSameNulls(x, y)
        && (x.IsValueType || x.NullableAnnotation == NullableAnnotation.Annotated == (y.NullableAnnotation == NullableAnnotation.Annotated));
}

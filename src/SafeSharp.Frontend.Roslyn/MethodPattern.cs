using Microsoft.CodeAnalysis;

namespace SafeSharp.Frontend.Roslyn;

/// <summary>
/// A method, and which of its type parameters and those of its type stand for owners. What a method does with a value of
/// a type parameter depends on nothing else: it moves, lends and frees an owner, and copies a value. So effects are
/// computed for each pattern and not for each instance, see ADR-0021.
/// </summary>
internal readonly struct MethodPattern : IEquatable<MethodPattern>
{
    private readonly string _owners;

    private MethodPattern(IMethodSymbol definition, string owners)
    {
        Definition = definition;
        _owners = owners;
    }

    public IMethodSymbol Definition { get; }

    /// <summary>The pattern with which generic code is checked: every type parameter without a constraint is an owner.</summary>
    public static MethodPattern OfDefinition(IMethodSymbol definition) => Of(definition.OriginalDefinition, SubsetTypes.IsOwner);

    /// <param name="method">With type arguments.</param>
    /// <param name="isOwner">Whether a type argument is an owner. It can contain type parameters of the calling method.</param>
    public static MethodPattern Of(IMethodSymbol method, Func<ITypeSymbol, bool> isOwner)
    {
        var definition = method.OriginalDefinition;
        if (method is { IsGenericMethod: false, ContainingType.IsGenericType: false })
        {
            return new MethodPattern(definition, "");
        }

        var parameters = definition.ContainingType.TypeParameters.Concat(definition.TypeParameters);
        var arguments = method.ContainingType.TypeArguments.Concat(method.TypeArguments);
        return new MethodPattern(definition, string.Concat(parameters.Zip(arguments)
            .Select(p => SubsetTypes.IsOwnerParameter(p.First) && isOwner(p.Second) ? 'o' : 'v')));
    }

    /// <summary>For each type parameter of the type and the method, whether it stands for an owner.</summary>
    public IEnumerable<(ITypeParameterSymbol Parameter, bool IsOwner)> Parameters =>
        Definition.ContainingType.TypeParameters.Concat(Definition.TypeParameters).Zip(_owners, (p, o) => (p, o == 'o'));

    public bool Equals(MethodPattern other) => SymbolEqualityComparer.Default.Equals(Definition, other.Definition) && _owners == other._owners;

    public override bool Equals(object? obj) => obj is MethodPattern other && Equals(other);

    public override int GetHashCode() => HashCode.Combine(SymbolEqualityComparer.Default.GetHashCode(Definition), _owners);
}

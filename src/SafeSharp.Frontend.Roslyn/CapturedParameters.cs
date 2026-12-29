using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Operations;

namespace SafeSharp.Frontend.Roslyn;

/// <summary>
/// Parameters of a primary constructor that the methods of the class use. C# keeps each in a field without a name, which comes after all
/// others here, see ADR-0047.
/// </summary>
internal sealed class CapturedParameters
{
    private readonly Dictionary<ISymbol, ImmutableArray<IParameterSymbol>> _parameters = new(SymbolEqualityComparer.Default);

    public CapturedParameters(IEnumerable<MethodBody> bodies)
    {
        foreach (var group in bodies.Where(b => b.Body is not null)
            .SelectMany(b => MethodBody.OperationsIn(b.Body!))
            .OfType<IParameterReferenceOperation>()
            .Where(IsUse)
            .Select(u => u.Parameter)
            .Distinct<IParameterSymbol>(SymbolEqualityComparer.Default)
            .GroupBy(p => p.ContainingType, SymbolEqualityComparer.Default))
        {
            _parameters.Add(group.Key!, [.. group.OrderBy(p => p.Ordinal)]);
        }
    }

    /// <summary>Whether an operation in the code of a method uses a parameter of a primary constructor. Its own constructor has no code.</summary>
    public static bool IsUse(IOperation operation) => operation is IParameterReferenceOperation { Parameter: var parameter } && IsOfPrimary(parameter)
        && !IsInInitializer(operation);

    /// <summary>The types of all parameters of the primary constructor of a class, whether or not it keeps them.</summary>
    public static IEnumerable<ITypeSymbol> TypesOf(INamedTypeSymbol type) => type.TypeKind != TypeKind.Class ? []
        : type.InstanceConstructors.Where(IsPrimary).SelectMany(c => c.Parameters).Select(p => p.Type);

    public static bool IsPrimary(IMethodSymbol method) =>
        method is { MethodKind: MethodKind.Constructor, DeclaringSyntaxReferences: [var reference] } && reference.GetSyntax() is TypeDeclarationSyntax;

    /// <summary>The parameters that a class keeps, in the order of their fields.</summary>
    /// <param name="type">With any type arguments.</param>
    public ImmutableArray<IParameterSymbol> Of(INamedTypeSymbol type) => _parameters.GetValueOrDefault(type.OriginalDefinition, []);

    private static bool IsOfPrimary(IParameterSymbol parameter) => parameter.ContainingSymbol is IMethodSymbol method && IsPrimary(method);

    private static bool IsInInitializer(IOperation operation) => operation.Syntax.Ancestors().TakeWhile(a => a is not BaseTypeDeclarationSyntax)
        .Any(a => a is EqualsValueClauseSyntax { Parent: PropertyDeclarationSyntax or VariableDeclaratorSyntax { Parent.Parent: FieldDeclarationSyntax } });
}

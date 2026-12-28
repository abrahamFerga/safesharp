using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;

namespace SafeSharp.Frontend.Roslyn;

/// <summary>
/// Local functions are methods that only the code around them can call. They use nothing of that code: no variable, no parameter,
/// no object and no type parameter, see ADR-0047.
/// </summary>
internal static class LocalFunctions
{
    /// <summary>What a local function uses of the code around it, each once, with the first place that uses it.</summary>
    public static IEnumerable<(string What, Location Location)> FindCaptured(IMethodSymbol function, IOperation body)
    {
        var found = new HashSet<string>(StringComparer.Ordinal);
        foreach (var type in function.Parameters.Select(p => p.Type).Append(function.ReturnType))
        {
            if (FindTypeParameter(function, type) is { } parameter && found.Add(NameOf(parameter)))
            {
                yield return (NameOf(parameter), function.Locations[0]);
            }
        }

        foreach (var operation in MethodBody.OperationsIn(body))
        {
            string? what = operation switch
            {
                ILocalReferenceOperation { Local: { IsConst: false } local } when !IsInside(local, function) => $"the variable '{local.Name}'",
                IParameterReferenceOperation { Parameter: var parameter } when !IsInside(parameter, function) => $"the parameter '{parameter.Name}'",
                IInstanceReferenceOperation { ReferenceKind: InstanceReferenceKind.ContainingTypeInstance } => "'this'",
                _ => TypesOf(operation).Select(t => FindTypeParameter(function, t)).FirstOrDefault(p => p is not null) is { } type ? NameOf(type) : null,
            };
            if (what is not null && found.Add(what))
            {
                yield return (what, operation.Syntax.GetLocation());
            }
        }

        static string NameOf(ITypeParameterSymbol parameter) => $"the type parameter '{parameter.Name}'";
    }

    private static bool IsInside(ISymbol symbol, IMethodSymbol function)
    {
        for (var container = symbol.ContainingSymbol; container is IMethodSymbol; container = container.ContainingSymbol)
        {
            if (SymbolEqualityComparer.Default.Equals(container, function))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>All types that the code of an operation depends on. A call of another local function does not depend on the type around it.</summary>
    private static IEnumerable<ITypeSymbol?> TypesOf(IOperation operation) => operation switch
    {
        IInvocationOperation { TargetMethod: var method } => [operation.Type, .. method.TypeArguments, .. method.MethodKind == MethodKind.LocalFunction ? [] : new[] { method.ContainingType }],
        IMemberReferenceOperation { Member: var member } => [operation.Type, member.ContainingType],
        IVariableDeclaratorOperation { Symbol: var local } => [local.Type],
        IDeclarationPatternOperation pattern => [pattern.MatchedType, pattern.NarrowedType],
        ITypePatternOperation pattern => [pattern.MatchedType],
        ISizeOfOperation { TypeOperand: var measured } => [measured],
        _ => [operation.Type],
    };

    /// <summary>A type parameter in a type that belongs to neither the function nor another one inside it.</summary>
    private static ITypeParameterSymbol? FindTypeParameter(IMethodSymbol function, ITypeSymbol? type) => type switch
    {
        ITypeParameterSymbol parameter => SymbolEqualityComparer.Default.Equals(parameter.DeclaringMethod, function) ? null : parameter,
        IArrayTypeSymbol array => FindTypeParameter(function, array.ElementType),
        INamedTypeSymbol named => named.TypeArguments.Select(t => FindTypeParameter(function, t)).FirstOrDefault(p => p is not null),
        _ => null,
    };
}

using Microsoft.CodeAnalysis;
using SafeSharp.IR;

namespace SafeSharp.Frontend.Roslyn;

/// <summary>
/// Checks that every method that implements one of an interface does only what the interface says, see ADR-0034. Generic code relies
/// on that, because it does not know which method it calls.
/// </summary>
internal static class InterfaceContracts
{
    public static void Check(IEnumerable<INamedTypeSymbol> types, ProgramEffects effects, DiagnosticSink sink)
    {
        var known = effects.ByDefinition();
        foreach (var type in types.Where(t => t.TypeKind is TypeKind.Class or TypeKind.Struct && !t.IsUnion))
        {
            foreach (var declaration in type.AllInterfaces.Where(i => !Sequences.IsInterface(i)).SelectMany(i => i.GetMembers().OfType<IMethodSymbol>()))
            {
                var method = type.FindImplementationForInterfaceMember(declaration) as IMethodSymbol
                    ?? throw new InvalidOperationException($"'{type}' does not implement '{declaration}'.");
                if (SmallTypes.IsGenerated(method))
                {
                    continue; // The 'Equals' of a record. It only compares.
                }

                if (method.DeclaringSyntaxReferences.IsEmpty)
                {
                    // It is one of the methods that every type has, such as GetHashCode, which programs cannot call either.
                    sink.Unsupported($"type '{type.Name}' without a method '{declaration.Name}' of its own for '{declaration.OriginalDefinition.ToDisplayString()}'", type.Locations[0]);
                    continue;
                }

                if (!known.Contains(method))
                {
                    sink.Unsupported($"method '{method.Name}' of type '{type.Name}' for '{declaration.OriginalDefinition.ToDisplayString()}' in this form", method.Locations[0]);
                    continue;
                }

                Check(declaration, method, [.. known[method].Select(e => e.Effects)], declaration.ContainingType.SpecialType == SpecialType.System_IDisposable || effects.IsExclusive(declaration.OriginalDefinition), sink);
            }

            if (Comparisons.OwnHash(type) is { } hash && known[hash].Any(e => e.Effects.IsExclusive))
            {
                sink.Error(DiagnosticCodes.SharedMutation, $"'{hash.Name}' changes its object, but a comparison must not change anything", hash.Locations[0]);
            }
        }
    }

    private static void Check(IMethodSymbol declaration, IMethodSymbol method, MethodEffects[] effects, bool canChange, DiagnosticSink sink)
    {
        string name = declaration.OriginalDefinition.ToDisplayString();
        if (!canChange && effects.Any(e => e.IsExclusive))
        {
            Error(DiagnosticCodes.SharedMutation, Comparisons.IsInterface(declaration.ContainingType)
                ? $"'{method.Name}' changes its object, but a comparison must not change anything"
                : $"'{method.Name}' changes its object, but '{name}' is declared with '[Pure]'");
        }

        if (effects.Any(e => e.Lends))
        {
            Error(DiagnosticCodes.MoveOutOfBorrow, $"'{method.Name}' lends what it returns, but whoever calls '{name}' becomes its owner");
        }

        // The official compiler only warns if they differ in what can be null.
        if (!HasSameNulls(declaration.ReturnType, method.ReturnType) || !declaration.Parameters.Zip(method.Parameters).All(p => HasSameNulls(p.First.Type, p.Second.Type)))
        {
            Error(DiagnosticCodes.MayBeNull, $"'{method.Name}' and '{name}' must agree on what can be null");
        }

        if (!declaration.Parameters.Zip(method.Parameters).All(p => p.First.RefKind == p.Second.RefKind && p.First.ScopedKind == p.Second.ScopedKind))
        {
            sink.Unsupported($"method '{method.Name}' with other kinds of parameters than '{name}'", method.Locations[0]);
        }

        // One method cannot do both, and a caller would not know which one it calls.
        if (!declaration.Parameters.Zip(method.Parameters).All(p => Comparisons.IsLent(p.First) == Comparisons.IsLent(p.Second)))
        {
            string comparison = method.Name == nameof(Equals) ? Comparisons.Equality : Comparisons.Order;
            sink.Unsupported(
                $"method '{method.Name}' for both '{comparison}<{method.ContainingType.Name}>' and '{name}', because the first one borrows its argument and the second one takes it; give the method of '{declaration.ContainingType.Name}' another name",
                method.Locations[0]);
        }

        void Error(string code, string message) => sink.Error(code, message, method.Locations[0]);
    }

    private static bool HasSameNulls(ITypeSymbol x, ITypeSymbol y) =>
        InstanceComparer.Instance.Equals(x, y) && SubsetTypes.CanBeNull(x) == SubsetTypes.CanBeNull(y);
}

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
        types = [.. types];
        foreach (var method in types.Where(t => t.TypeKind == TypeKind.Interface).SelectMany(t => t.GetMembers().OfType<IMethodSymbol>()).Where(m => !m.IsAbstract && !MethodEffects.LacksPure(m)))
        {
            if (known[method].Any(e => e.Effects.IsExclusive))
            {
                sink.Error(DiagnosticCodes.SharedMutation, $"'{method.Name}' is declared with '[Pure]', but it calls a method without '[Pure]' on its object", method.Locations[0]);
            }
        }

        foreach (var type in types.Where(t => t.TypeKind is TypeKind.Class or TypeKind.Struct && !t.IsUnion))
        {
            foreach (var declaration in type.AllInterfaces.Where(i => !Sequences.IsInterface(i)).SelectMany(i => i.GetMembers().OfType<IMethodSymbol>()))
            {
                var method = type.FindImplementationForInterfaceMember(declaration) as IMethodSymbol
                    ?? throw new InvalidOperationException($"'{type}' does not implement '{declaration}'.");
                if (MethodEffects.IsDeclaration(method))
                {
                    // For a struct, .NET calls the code of the interface on a copy.
                    if (type.IsValueType && FindChange(type, method, known) is { } change)
                    {
                        sink.Unsupported($"struct '{type.Name}' without a method '{method.Name}' of its own, because the one of '{method.ContainingType.Name}' calls '{change.Name}', which changes the struct, and C# would change a copy", type.Locations[0]);
                    }

                    continue;
                }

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

    /// <summary>A method of a struct that changes it and that the code of an interface calls, directly or through other such code.</summary>
    private static IMethodSymbol? FindChange(INamedTypeSymbol type, IMethodSymbol code, ILookup<ISymbol, (string Owners, MethodEffects Effects)> known)
    {
        var pending = new Stack<IMethodSymbol>([code]);
        var visited = new HashSet<ISymbol>(SymbolEqualityComparer.Default);
        while (pending.TryPop(out var next))
        {
            if (!visited.Add(next.OriginalDefinition))
            {
                continue;
            }

            foreach (var called in known[next.OriginalDefinition].SelectMany(e => e.Effects.CalledOnThis()))
            {
                var declaration = type.AllInterfaces.SelectMany(i => i.GetMembers().OfType<IMethodSymbol>()).First(m => SymbolEqualityComparer.Default.Equals(m.OriginalDefinition, called.OriginalDefinition));
                var method = (IMethodSymbol)type.FindImplementationForInterfaceMember(declaration)!;
                if (MethodEffects.IsDeclaration(method))
                {
                    pending.Push(method);
                }
                else if (known[method.OriginalDefinition].Any(e => e.Effects.IsExclusive))
                {
                    return method;
                }
            }
        }

        return null;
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

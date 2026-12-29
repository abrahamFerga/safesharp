using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Operations;

namespace SafeSharp.Frontend.Roslyn;

/// <summary>Finds the code of every member of the types of a program that passed the syntax allowlist.</summary>
internal sealed class MemberReader(IReadOnlyDictionary<SyntaxTree, SemanticModel> models)
{
    /// <summary>In source order, with the accessors of a property in place of the property.</summary>
    public ImmutableArray<MethodBody> Read(IEnumerable<INamedTypeSymbol> types)
    {
        var bodies = ImmutableArray.CreateBuilder<MethodBody>();
        foreach (var type in types.Where(t => t.TypeKind != TypeKind.Enum))
        {
            var initializers = ReadInitializers(type);
            int before = bodies.Count;
            foreach (var method in type.GetMembers().OfType<IMethodSymbol>())
            {
                bool isConstructor = method.MethodKind == MethodKind.Constructor;
                if (Comparisons.IsUnusedEquals(method) || Sequences.IsUnused(method))
                {
                    continue; // Nothing calls it.
                }

                if (!method.IsImplicitlyDeclared)
                {
                    if (method.IsAbstract)
                    {
                        bodies.Add(new MethodBody(method, Body: null, []));
                    }
                    else if (SmallTypes.IsPrimaryConstructor(method))
                    {
                        bodies.Add(new MethodBody(method, Body: null, initializers) { Positional = SmallTypes.PositionalOf(method) });
                    }
                    else if (CapturedParameters.IsPrimary(method))
                    {
                        bodies.Add(new MethodBody(method, Body: null, initializers));
                    }
                    else if (ReadBody(method) is { } body)
                    {
                        bodies.Add(new MethodBody(method, body, isConstructor ? initializers : []));
                        AddLocalFunctions(body);
                    }
                }
                else if (isConstructor && type.TypeKind == TypeKind.Class && (!initializers.IsEmpty || NeedsValues(type)))
                {
                    bodies.Add(new MethodBody(method, Body: null, initializers));
                }
            }

            if (bodies.Skip(before).Any(b => !b.Initializers.IsEmpty))
            {
                foreach (var (_, value) in initializers)
                {
                    AddLocalFunctions(value); // Of lambdas.
                }
            }
        }

        return bodies.ToImmutable();

        // Also those inside others and in lambdas.
        void AddLocalFunctions(IOperation code) => bodies.AddRange(code.Descendants().OfType<ILocalFunctionOperation>().Select(f => new MethodBody(f.Symbol, f.Body, [])));
    }

    /// <summary>Whether a field would start as null or as an empty union and must not, which the analysis of the constructor reports.</summary>
    private static bool NeedsValues(INamedTypeSymbol type) =>
        SubsetTypes.InstanceFields(type).Any(f => !SubsetTypes.HasDefault(f.Type) && (!SubsetTypes.IsMovedStruct(f.Type) || SubsetTypes.IsUnion(f.Type)) && !SubsetTypes.CanBeNull(f.Type));

    /// <summary>Returns null for the accessors of a property that is a field.</summary>
    private IBlockOperation? ReadBody(IMethodSymbol method)
    {
        var syntax = method.DeclaringSyntaxReferences[0].GetSyntax();
        return models[syntax.SyntaxTree].GetOperation(syntax) switch
        {
            IMethodBodyBaseOperation body => body.BlockBody ?? body.ExpressionBody,
            IBlockOperation body => body, // The expression of a property without accessors.
            null when syntax is AccessorDeclarationSyntax { Body: null, ExpressionBody: null } => null,
            var other => throw new InvalidOperationException($"No body for method '{method.Name}' but {other?.Kind.ToString() ?? "nothing"}."),
        };
    }

    private ImmutableArray<(IFieldSymbol Field, IOperation Value)> ReadInitializers(INamedTypeSymbol type)
    {
        var initializers = ImmutableArray.CreateBuilder<(IFieldSymbol, IOperation)>();
        foreach (var field in SubsetTypes.InstanceFields(type))
        {
            if (SubsetTypes.InitializerOf(field.AssociatedSymbol ?? field) is { } syntax)
            {
                var initializer = models[syntax.SyntaxTree].GetOperation(syntax) as ISymbolInitializerOperation
                    ?? throw new InvalidOperationException($"No operation tree for the initializer of '{field.Name}'.");
                initializers.Add((field, initializer.Value));
            }
        }

        return initializers.ToImmutable();
    }
}

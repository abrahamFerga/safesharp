using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace SafeSharp.Frontend.Roslyn;

/// <summary>The types and the code of source files in which everything belongs to the subset.</summary>
internal sealed record SubsetValidation(ImmutableArray<INamedTypeSymbol> Types, ImmutableArray<MethodBody> Bodies)
{
    /// <summary>Returns null after reporting an error.</summary>
    public static SubsetValidation? Run(Compilation compilation, IReadOnlyList<SyntaxTree> trees, DiagnosticSink sink)
    {
        var models = trees.ToDictionary(t => t, t => compilation.GetSemanticModel(t));
        foreach (var tree in trees)
        {
            new SubsetSyntaxValidator(models[tree], sink).Validate((CompilationUnitSyntax)tree.GetRoot());
        }

        if (sink.HasErrors)
        {
            return null;
        }

        var operations = new SubsetOperationValidator(compilation, sink);
        var types = ImmutableArray.CreateBuilder<INamedTypeSymbol>();
        foreach (var syntax in trees.SelectMany(t => t.GetRoot().DescendantNodes(n => n is CompilationUnitSyntax or BaseNamespaceDeclarationSyntax))
            .OfType<BaseTypeDeclarationSyntax>())
        {
            var type = models[syntax.SyntaxTree].GetDeclaredSymbol(syntax) as INamedTypeSymbol
                ?? throw new InvalidOperationException($"No symbol for type '{syntax.Identifier.ValueText}'.");
            operations.Validate(syntax, type);
            types.Add(type);
        }

        var bodies = new MemberReader(models).Read(types);
        foreach (var (method, body, initializers) in bodies)
        {
            if (!operations.Validate(method))
            {
                continue;
            }

            if (method.MethodKind == MethodKind.LocalFunction && LocalFunctions.FindCaptured(method, body!).ToArray() is { Length: > 0 } captured)
            {
                foreach (var (what, location) in captured)
                {
                    sink.Unsupported($"{what} in the local function '{method.Name}', which belongs to the code around it; {(what.StartsWith("the type", StringComparison.Ordinal) ? "declare a type parameter for the function itself" : "pass it as an argument")}", location);
                }

                continue;
            }

            foreach (var code in initializers.Select(i => i.Value).Append(body).OfType<IOperation>())
            {
                operations.Validate(code);
            }
        }

        return sink.HasErrors ? null : new SubsetValidation(types.ToImmutable(), bodies);
    }
}

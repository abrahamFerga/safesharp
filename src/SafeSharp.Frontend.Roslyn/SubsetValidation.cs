using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Operations;
using SafeSharp.IR;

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

        var sizes = new Dictionary<ISymbol, int>(SymbolEqualityComparer.Default);
        foreach (var field in types.SelectMany(t => t.GetMembers()).OfType<IFieldSymbol>().Where(f => f is { IsStatic: true, IsConst: false, IsImplicitlyDeclared: false } && ConstantFields.Reject(f) is null))
        {
            int known = sink.Count;
            operations.Validate(ConstantFields.ValueOf(field, compilation));
            if (sink.Count == known && ConstantFields.FindEffect(field, compilation) is var (part, reason))
            {
                sink.Unsupported(reason, part.Syntax.GetLocation());
            }

            if (ConstantFields.SizeOf(field, compilation, sizes) > ConstantFields.MaxSize)
            {
                sink.Error(
                    DiagnosticCodes.ProgramTooComplex,
                    $"the value of '{field.Name}' has more than {ConstantFields.MaxSize} operations, counting those of the fields that it uses; use a constant for some of them",
                    field.Locations[0]);
            }
        }

        foreach (var syntax in trees.SelectMany(t => t.GetRoot().DescendantNodes(n => n is CompilationUnitSyntax or BaseNamespaceDeclarationSyntax)).OfType<DelegateDeclarationSyntax>())
        {
            operations.Validate(syntax, models[syntax.SyntaxTree].GetDeclaredSymbol(syntax) as INamedTypeSymbol
                ?? throw new InvalidOperationException($"No symbol for delegate '{syntax.Identifier.ValueText}'."));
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

        CheckPrimaryConstructors(bodies, sink);
        return sink.HasErrors ? null : new SubsetValidation(types.ToImmutable(), bodies);
    }

    /// <summary>A parameter of a primary constructor either gives fields their values or is one itself, see ADR-0047.</summary>
    private static void CheckPrimaryConstructors(ImmutableArray<MethodBody> bodies, DiagnosticSink sink)
    {
        var captured = new CapturedParameters(bodies);
        foreach (var constructor in bodies.Where(b => CapturedParameters.IsPrimary(b.Symbol)))
        {
            foreach (var parameter in captured.Of(constructor.Symbol.ContainingType))
            {
                string advice = $"declare a field for it, such as 'private readonly {parameter.Type.ToDisplayString()} _{parameter.Name} = {parameter.Name};', and use only that";
                string? reason = constructor.Symbol.ContainingType.IsValueType ? $"the parameter '{parameter.Name}' of the primary constructor of a struct in a method; {advice}"
                    : SubsetTypes.IsResource(parameter.Type) ? $"the parameter '{parameter.Name}' in a method, because a resource can only be in a variable of the method that closes it"
                    : constructor.Initializers.SelectMany(i => i.Value.DescendantsAndSelf()).OfType<IParameterReferenceOperation>().Any(p => SymbolEqualityComparer.Default.Equals(p.Parameter, parameter))
                        ? $"the parameter '{parameter.Name}' both in a method and for the value of a field, because the class would keep it twice; {advice}"
                    : null;
                if (reason is not null)
                {
                    sink.Unsupported(reason, parameter.Locations[0]);
                }
            }
        }
    }
}

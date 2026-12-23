using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Text;
using SafeSharp.IR;

namespace SafeSharp.Frontend.Roslyn;

/// <summary>
/// Decides which diagnostics of the instances of generic code a program gets, see ADR-0021. Those of the instance with
/// which the code is checked are errors of the code. Another instance can only have errors if that one does, perhaps with
/// other codes, and then they say nothing new. If it has errors all the same, the program is rejected, and the message
/// names the instance.
/// </summary>
internal sealed class InstanceDiagnostics(SemanticModel model, DiagnosticSink sink)
{
    private readonly List<CompilerDiagnostic> _found = [];

    /// <param name="diagnostics">With their methods.</param>
    public void AddRange(IEnumerable<CompilerDiagnostic> diagnostics) => _found.AddRange(diagnostics);

    /// <summary>Passes on what was found since the last call.</summary>
    /// <param name="methods">In the order of their identifiers.</param>
    public void Report(ProgramSymbols symbols, IReadOnlyList<MirMethod> methods)
    {
        var reported = new HashSet<(string Code, SourceSpan? Span)>();
        var invalid = new HashSet<IMethodSymbol>(SymbolEqualityComparer.Default);
        foreach (var diagnostic in _found.Where(d => !IsOfOtherInstance(d)))
        {
            reported.Add((diagnostic.Code, diagnostic.Span));
            invalid.Add(DefinitionOf(diagnostic));
            sink.Add(Explain(diagnostic) with { Method = null });
        }

        foreach (var diagnostic in _found.Where(d => IsOfOtherInstance(d) && !invalid.Contains(DefinitionOf(d))))
        {
            if (reported.Add((diagnostic.Code, diagnostic.Span)))
            {
                string name = methods[MethodOf(diagnostic).Index].Name;
                sink.Add(diagnostic with { Method = null, Message = $"{diagnostic.Message}; only in the instance '{name}', which is a bug of SafeSharp" });
            }
        }

        _found.Clear();

        bool IsOfOtherInstance(CompilerDiagnostic diagnostic) =>
            ProgramSymbols.StandsForOwners(symbols.Methods[MethodOf(diagnostic).Index].Method) && !symbols.IsPlaceholder(MethodOf(diagnostic));

        IMethodSymbol DefinitionOf(CompilerDiagnostic diagnostic) => symbols.Methods[MethodOf(diagnostic).Index].Method.OriginalDefinition;

        CompilerDiagnostic Explain(CompilerDiagnostic diagnostic) => Suggest(diagnostic with
        {
            Message = diagnostic.Message.Replace(Placeholder.Name, NameOfPlaceholder(DefinitionOf(diagnostic)), StringComparison.Ordinal),
        });

        CompilerDiagnostic Suggest(CompilerDiagnostic diagnostic) =>
            diagnostic.Code is DiagnosticCodes.UseAfterMove or DiagnosticCodes.MaybeMoved
            && symbols.IsPlaceholder(MethodOf(diagnostic))
            && FindParameter(diagnostic.Span) is { } parameter
                ? diagnostic with
                {
                    Message = $"{diagnostic.Message}; '{parameter.Name}' can stand for a class, whose objects move; "
                        + $"with 'where {parameter.Name} : unmanaged' its values are copied",
                }
                : diagnostic;
    }

    /// <summary>What a message calls the placeholder: the type parameter, if it can only be one.</summary>
    private static string NameOfPlaceholder(IMethodSymbol definition)
    {
        ITypeParameterSymbol[] parameters = [.. definition.ContainingType.TypeParameters.Concat(definition.TypeParameters).Where(SubsetTypes.IsOwnerParameter)];
        return parameters is [var only] ? only.Name : "any type";
    }

    private static MethodId MethodOf(CompilerDiagnostic diagnostic) =>
        diagnostic.Method ?? throw new InvalidOperationException($"No method for {diagnostic}.");

    /// <summary>The type parameter that is the type of the expression at this place, or null.</summary>
    private ITypeSymbol? FindParameter(SourceSpan? span)
    {
        if (span is null)
        {
            return null;
        }

        var lines = model.SyntaxTree.GetText().Lines;
        var range = TextSpan.FromBounds(
            lines.GetPosition(new LinePosition(span.StartLine - 1, span.StartColumn - 1)),
            lines.GetPosition(new LinePosition(span.EndLine - 1, span.EndColumn - 1)));
        var type = model.SyntaxTree.GetRoot().FindNode(range, getInnermostNodeForTie: true) is ExpressionSyntax expression
            ? model.GetTypeInfo(expression).Type
            : null;
        return SubsetTypes.IsOwnerParameter(type) ? type : null;
    }
}

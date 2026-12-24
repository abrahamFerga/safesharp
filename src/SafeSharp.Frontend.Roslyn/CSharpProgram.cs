using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Text;

namespace SafeSharp.Frontend.Roslyn;

/// <summary>How the official compiler reads a program. All compilations share the symbols of .NET.</summary>
internal static class CSharpProgram
{
    public static readonly CSharpCompilationOptions Options = new CSharpCompilationOptions(
        OutputKind.ConsoleApplication,
        checkOverflow: false,
        allowUnsafe: false,
        nullableContextOptions: NullableContextOptions.Enable,
        deterministic: true,
        concurrentBuild: false).WithSyntaxTreeOptionsProvider(new NothingIsGenerated());

    private static readonly Lazy<CSharpCompilation> Empty = new(() =>
    {
        var compilation = CSharpCompilation.Create("Program", [], [.. ReferenceAssemblies.Net110, ReferenceAssemblies.Core], Options);

        // Creates the symbols of .NET before any other thread can. Compilations that start at the same time would each
        // create their own, and the library would then not know the types of the programs.
        _ = compilation.SourceModule.ReferencedAssemblySymbols;
        return compilation;
    });

    public static SyntaxTree Parse(SourceText source, string path) => CSharpSyntaxTree.ParseText(
        source,
        new CSharpParseOptions(RoslynFrontend.SourceLanguageVersion, DocumentationMode.None, SourceCodeKind.Regular),
        path);

    public static CSharpCompilation Create(params IEnumerable<SyntaxTree> trees) => Empty.Value.AddSyntaxTrees(trees);

    /// <summary>
    /// In a file that looks generated, such as <c>Model.g.cs</c>, the official compiler does not track null, and types do not say
    /// whether they can be null. That changes its warnings but no program, so here every file counts as written by hand.
    /// </summary>
    private sealed class NothingIsGenerated : SyntaxTreeOptionsProvider
    {
        public override GeneratedKind IsGenerated(SyntaxTree tree, CancellationToken cancellationToken) => GeneratedKind.NotGenerated;

        public override bool TryGetDiagnosticValue(SyntaxTree tree, string diagnosticId, CancellationToken cancellationToken, out ReportDiagnostic severity)
        {
            severity = ReportDiagnostic.Default;
            return false;
        }

        public override bool TryGetGlobalDiagnosticValue(string diagnosticId, CancellationToken cancellationToken, out ReportDiagnostic severity)
        {
            severity = ReportDiagnostic.Default;
            return false;
        }
    }
}

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Text;

namespace SafeSharp.Frontend.Roslyn;

/// <summary>How the official compiler reads a program. All compilations share the symbols of .NET.</summary>
internal static class CSharpProgram
{
    /// <summary>
    /// What the official compiler only warns about, for compatibility: a struct of another assembly that is read, returned or left in
    /// an <c>out</c> parameter before it has a value, if it only lacks fields that the program cannot see. Unions of SafeSharp.Core
    /// have such a field. On .NET a variable then keeps the value of the last round of a loop.
    /// </summary>
    private static readonly string[] Unassigned = ["CS8880", "CS8881", "CS8882", "CS8883", "CS8884", "CS8885", "CS8886", "CS8887"];

    public static readonly CSharpCompilationOptions Options = new CSharpCompilationOptions(
        OutputKind.ConsoleApplication,
        checkOverflow: false,
        allowUnsafe: false,
        nullableContextOptions: NullableContextOptions.Enable,
        deterministic: true,
        concurrentBuild: false,
        reportSuppressedDiagnostics: true, // A #pragma cannot switch these errors off, see DiagnosticSink.
        warningLevel: 5, // The first level that has them.
        specificDiagnosticOptions: Unassigned.Select(id => KeyValuePair.Create(id, ReportDiagnostic.Error))).WithSyntaxTreeOptionsProvider(new NothingIsGenerated());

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

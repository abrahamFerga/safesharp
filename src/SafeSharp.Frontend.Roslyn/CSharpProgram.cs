using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Text;

namespace SafeSharp.Frontend.Roslyn;

/// <summary>How the official compiler reads a program. All compilations share the symbols of .NET.</summary>
internal static class CSharpProgram
{
    public static readonly CSharpCompilationOptions Options = new(
        OutputKind.ConsoleApplication,
        checkOverflow: false,
        allowUnsafe: false,
        nullableContextOptions: NullableContextOptions.Enable,
        deterministic: true,
        concurrentBuild: false);

    private static readonly Lazy<CSharpCompilation> Empty = new(() =>
    {
        var compilation = CSharpCompilation.Create("Program", [], ReferenceAssemblies.Net110, Options);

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
}

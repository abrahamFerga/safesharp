using System.Collections.Concurrent;
using Microsoft.CodeAnalysis.Text;
using SafeSharp.Analysis;
using SafeSharp.Frontend.Roslyn;
using SafeSharp.IR;

namespace SafeSharp.IntegrationTests;

/// <summary>What the middle end gets for every fixture and example that comes so far, with the library that it uses.</summary>
internal static class LoweredPrograms
{
    /// <summary>Errors that are only found after references got their ends, so such a program also reaches the analysis.</summary>
    private static readonly string[] LaterErrors =
    [
        DiagnosticCodes.UseAfterMove, DiagnosticCodes.MoveWhileBorrowed, DiagnosticCodes.ConflictingBorrow, DiagnosticCodes.EscapingReference,
        DiagnosticCodes.MaybeMoved, DiagnosticCodes.AccessWhileBorrowed, DiagnosticCodes.MayBeNull,
    ];

    /// <summary>Every file for itself, and the examples and fixtures that are folders. Sorted by name.</summary>
    public static readonly Lazy<((string Name, MirProgram Program)[] Lowered, int Sources)> All = new(() =>
    {
        string[] roots = [.. new[] { "fixtures", "examples" }.Select(d => Path.Combine(AppContext.BaseDirectory, d))];
        string[] files = [.. roots.SelectMany(d => Directory.GetFiles(d, "*.cs", SearchOption.AllDirectories))];
        string[] folders = [.. files.GroupBy(f => Path.GetDirectoryName(f)!).Where(g => g.Count(HasMain) == 1 && g.Count() > 1).Select(g => g.Key)];
        var lowered = new ConcurrentBag<(string Name, MirProgram Program)>();
        Load.ForEach(files.Concat(folders), source =>
        {
            if (Lower(ManagedOracle.Sources(source)) is { } program)
            {
                Assert.Empty(MirVerifier.CheckLowered(program));
                lowered.Add((NameOf(source), program));
            }
        });
        return ([.. lowered.OrderBy(p => p.Name, StringComparer.Ordinal)], files.Length + folders.Length);

        static bool HasMain(string file) => File.ReadAllText(file).Contains(" Main(", StringComparison.Ordinal);
    });

    public static string NameOf(string source) => Path.GetRelativePath(AppContext.BaseDirectory, source).Replace('\\', '/');

    /// <summary>
    /// The steps of <see cref="RoslynFrontend"/> before the analysis, which has no result of its own. Null if an error ends
    /// the compilation before that. The numbers make the names unique, as the verifier requires.
    /// </summary>
    internal static MirProgram? Lower(string[] paths)
    {
        // Relative names, because they are in the file of a program, and random changes to it must not depend on the folder of the repository.
        SourceFile[] files = [.. paths.Select(p => new SourceFile(NameOf(p), File.ReadAllBytes(p)))];
        var compiled = RoslynFrontend.Compile(files);
        if (compiled.Diagnostics.Any(d => d.Severity == DiagnosticSeverity.Error && !LaterErrors.Contains(d.Code)))
        {
            return null;
        }

        var sink = new DiagnosticSink([.. files.Select(f => f.DisplayPath)]);
        var trees = files.Select(f => CSharpProgram.Parse(SourceText.From(f.Content, f.Content.Length), f.DisplayPath)).ToArray();
        var compilation = CSharpProgram.Create(trees);
        if (SubsetValidation.Run(compilation, trees, sink) is not { } valid)
        {
            return null;
        }

        var symbols = new ProgramSymbols(compilation, valid.Types, valid.Bodies);
        var methods = RoslynFrontend.LowerMethods(symbols, sink);
        if (sink.HasErrors)
        {
            return null;
        }

        if (compiled.Program is { } verified)
        {
            // The compiler itself must have analyzed the same methods. Those that it only checks are not in its result.
            Assert.Equal(
                verified.Program.Methods.Select(CountEnds),
                StringLending.Run(new MirProgram([.. symbols.Classes], [.. methods.Take(symbols.Native.Methods)], verified.Program.EntryPoint)).Methods.Select(m => CountEnds(ReferenceLivenessPortTests.Analyze(m))));
        }

        return new MirProgram(
            [.. symbols.Classes.Select((c, i) => c with { Name = $"{c.Name}#{i}" })],
            [.. methods.Select((m, i) => m with { Name = $"{m.Name}#{i}" })],
            symbols.GetMethod(compilation.GetEntryPoint(CancellationToken.None)!));

        static int CountEnds(MirMethod method) => method.Blocks.Sum(b => b.Statements.Count(s => ReferenceLivenessPortTests.IsEndOfReference(method, s)));
    }
}

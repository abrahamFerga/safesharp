using System.Runtime.ExceptionServices;
using System.Text;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Operations;
using Microsoft.CodeAnalysis.Text;
using SafeSharp.Analysis;
using SafeSharp.IR;

namespace SafeSharp.Frontend.Roslyn;

/// <summary>
/// Source text to verified MIR: official C# compilation, entry point check, syntax allowlist, operation allowlist,
/// lowering, recursion and ownership checks, and MIR verification. A stage runs only if the previous ones reported no
/// errors.
/// </summary>
public static class RoslynFrontend
{
    /// <summary>Language version of accepted application sources; the managed build must use the same one.</summary>
    public const LanguageVersion SourceLanguageVersion = LanguageVersion.CSharp12;

    public const string EntryPointClass = "Program";

    /// <summary>
    /// Deepest accepted syntax tree. The official compiler must accept every program that SafeSharp accepts, but it is
    /// limited by its stack and gives up at a depth that depends on the construct and on how busy the machine is. The
    /// lowest one observed is 500 levels, see ADR-0001.
    /// </summary>
    public const int MaxSyntaxDepth = 250;

    /// <summary>Ample for <see cref="MaxSyntaxDepth"/>, whatever the stack of the caller is.</summary>
    private const int AnalysisStackSize = 16 * 1024 * 1024;

    private static readonly UTF8Encoding StrictUtf8 = new(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true);

    /// <summary>
    /// Decodes like the official compiler, except that it does not fall back to the machine's ANSI code page: the same
    /// bytes would then be different programs on different machines.
    /// </summary>
    public static FrontendResult Compile(string displayPath, byte[] source)
    {
        SourceText text;
        try
        {
            // The array overload recognizes the same byte order marks as csc; the stream overload also accepts UTF-32.
            text = SourceText.From(source, source.Length, StrictUtf8);
        }
        catch (DecoderFallbackException)
        {
            var sink = new DiagnosticSink(displayPath);
            sink.Error(
                DiagnosticCodes.InvalidSourceEncoding,
                "the source file is not valid UTF-8 or UTF-16 text with a byte order mark; save it as UTF-8",
                span: null);
            return new FrontendResult(sink.ToSorted(), Program: null);
        }

        return Compile(displayPath, text);
    }

    public static FrontendResult Compile(string displayPath, string source) =>
        Compile(displayPath, SourceText.From(source));

    private static FrontendResult Compile(string displayPath, SourceText source)
    {
        var sink = new DiagnosticSink(displayPath);
        VerifiedMirProgram? program = null;
        ExceptionDispatchInfo? failure = null;
        var thread = new Thread(
            () =>
            {
                try
                {
                    program = Compile(sink, displayPath, source);
                }
                catch (Exception exception)
                {
                    failure = ExceptionDispatchInfo.Capture(exception);
                }
            },
            AnalysisStackSize);
        thread.Start();
        thread.Join();
        failure?.Throw();
        return new FrontendResult(sink.ToSorted(), sink.HasErrors ? null : program);
    }

    private static VerifiedMirProgram? Compile(DiagnosticSink sink, string displayPath, SourceText source)
    {
        var tree = CSharpSyntaxTree.ParseText(
            source,
            new CSharpParseOptions(SourceLanguageVersion, DocumentationMode.None, SourceCodeKind.Regular),
            displayPath);
        var root = tree.GetCompilationUnitRoot();
        if (FindExcessiveNesting(root) is { } nested)
        {
            sink.Error(
                DiagnosticCodes.ProgramTooComplex,
                $"the program is nested deeper than {MaxSyntaxDepth} syntax levels; split large expressions or statements",
                sink.ToSpan(nested.GetFirstToken().GetLocation()));
            return null;
        }

        var compilation = CSharpCompilation.Create(
            "Program",
            [tree],
            ReferenceAssemblies.Net100,
            new CSharpCompilationOptions(
                OutputKind.ConsoleApplication,
                checkOverflow: false,
                allowUnsafe: false,
                nullableContextOptions: NullableContextOptions.Enable,
                deterministic: true,
                concurrentBuild: false));
        if (!CheckIsValidCSharp(compilation, sink))
        {
            return null;
        }

        var entryPoint = compilation.GetEntryPoint(CancellationToken.None)
            ?? throw new InvalidOperationException("The C# compiler reported neither an entry point nor an error.");
        CheckEntryPoint(entryPoint, sink);
        if (sink.HasErrors)
        {
            return null;
        }

        var model = compilation.GetSemanticModel(tree);
        new SubsetSyntaxValidator(model, sink).Validate(root);
        if (sink.HasErrors)
        {
            return null;
        }

        var owners = new List<INamedTypeSymbol>();
        var bodies = new List<(IMethodSymbol Symbol, IBlockOperation Body)>();
        var operations = new SubsetOperationValidator(compilation, sink);
        foreach (var syntax in root.Members.Cast<ClassDeclarationSyntax>())
        {
            var symbol = model.GetDeclaredSymbol(syntax)
                ?? throw new InvalidOperationException($"No symbol for class '{syntax.Identifier.ValueText}'.");
            if (!symbol.IsStatic)
            {
                operations.Validate(syntax, symbol);
                owners.Add(symbol);
            }
        }

        foreach (var syntax in root.Members.SelectMany(m => ((ClassDeclarationSyntax)m).Members).OfType<MethodDeclarationSyntax>())
        {
            var symbol = model.GetDeclaredSymbol(syntax)
                ?? throw new InvalidOperationException($"No symbol for method '{syntax.Identifier.ValueText}'.");
            var operation = model.GetOperation(syntax) as IMethodBodyOperation
                ?? throw new InvalidOperationException($"No operation tree for method '{syntax.Identifier.ValueText}'.");
            operations.Validate(syntax, symbol, operation);
            if (operation.BlockBody is { } body)
            {
                bodies.Add((symbol, body));
            }
        }

        return sink.HasErrors ? null : Lower(entryPoint, owners, bodies, sink);
    }

    /// <summary>Returns a node at the first level beyond the limit. Uses its own stack, so any depth is safe.</summary>
    private static SyntaxNode? FindExcessiveNesting(SyntaxNode root)
    {
        var pending = new Stack<(SyntaxNode Node, int Depth)>([(root, 1)]);
        while (pending.TryPop(out var item))
        {
            if (item.Depth > MaxSyntaxDepth)
            {
                return item.Node;
            }

            foreach (var child in item.Node.ChildNodes())
            {
                pending.Push((child, item.Depth + 1));
            }
        }

        return null;
    }

    /// <summary>
    /// Some limits, such as the length of a metadata name or the number of locals, are only checked while emitting, so
    /// analysis diagnostics alone do not prove that the official compiler accepts the program.
    /// </summary>
    private static bool CheckIsValidCSharp(CSharpCompilation compilation, DiagnosticSink sink)
    {
        foreach (var diagnostic in compilation.GetDiagnostics())
        {
            sink.Add(diagnostic);
        }

        if (sink.HasErrors)
        {
            return false;
        }

        var emitted = compilation.Emit(Stream.Null);
        foreach (var diagnostic in emitted.Diagnostics)
        {
            sink.Add(diagnostic);
        }

        return emitted.Success || sink.HasErrors
            ? !sink.HasErrors
            : throw new InvalidOperationException("The C# compiler failed without reporting an error.");
    }

    private static void CheckEntryPoint(IMethodSymbol entryPoint, DiagnosticSink sink)
    {
        if (entryPoint.DeclaringSyntaxReferences is not [var declaration, ..]
            || declaration.GetSyntax() is not MethodDeclarationSyntax syntax)
        {
            return; // Top-level statements; the syntax allowlist rejects them with a precise location.
        }

        if (entryPoint.ContainingType.Name != EntryPointClass)
        {
            sink.Error(
                DiagnosticCodes.InvalidEntryPoint,
                $"the entry point must be declared in a class named '{EntryPointClass}', not '{entryPoint.ContainingType.Name}'",
                entryPoint.ContainingType.Locations[0]);
        }
        else if (entryPoint.Parameters.Length > 0 || entryPoint.ReturnType.SpecialType != SpecialType.System_Int32)
        {
            sink.Error(
                DiagnosticCodes.InvalidEntryPoint,
                "the entry point must be 'static int Main()'",
                syntax.Identifier.GetLocation());
        }
    }

    private static VerifiedMirProgram? Lower(
        IMethodSymbol entryPoint,
        List<INamedTypeSymbol> owners,
        List<(IMethodSymbol Symbol, IBlockOperation Body)> bodies,
        DiagnosticSink sink)
    {
        var symbols = new ProgramSymbols(owners, bodies.Select(b => b.Symbol));
        var program = new MirProgram(
            symbols.Classes,
            [.. bodies.Select(b => MethodLowerer.Lower(b.Symbol, b.Body, symbols, sink))],
            symbols.Methods[entryPoint]);
        var problems = MirVerifier.CheckLowered(program);
        if (!problems.IsEmpty)
        {
            throw new InvalidOperationException($"Lowering produced invalid MIR:\n{string.Join('\n', problems)}");
        }

        foreach (var (caller, call) in CallGraph.FindRecursiveCalls(program))
        {
            sink.Error(
                DiagnosticCodes.RecursiveCall,
                $"recursive call from '{program.Methods[caller.Index].Name}' to '{program.Methods[call.Callee.Index].Name}' "
                + "is not supported until stack overflow behavior is specified",
                call.Span);
        }

        var ownership = OwnershipAnalysis.Run(program);
        foreach (var diagnostic in ownership.Diagnostics.Concat(BorrowAnalysis.Run(program)))
        {
            sink.Add(diagnostic);
        }

        if (sink.HasErrors || ownership.Program is not { } elaborated)
        {
            return null;
        }

        if (!MirVerifier.TryVerify(elaborated, out var verified, out var errors))
        {
            throw new InvalidOperationException($"Ownership elaboration produced invalid MIR:\n{string.Join('\n', errors)}");
        }

        return verified;
    }
}

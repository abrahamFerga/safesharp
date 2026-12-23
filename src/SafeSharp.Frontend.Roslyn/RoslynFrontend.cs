using System.Collections.Immutable;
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
/// lowering, ownership and borrowing checks, and MIR verification. A stage runs only if the previous ones reported no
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
        FrontendResult? result = null;
        ExceptionDispatchInfo? failure = null;
        var thread = new Thread(
            () =>
            {
                try
                {
                    result = Compile(sink, displayPath, source);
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
        return sink.HasErrors || result is null ? new FrontendResult(sink.ToSorted(), Program: null) : result with { Diagnostics = sink.ToSorted() };
    }

    /// <returns>Without the diagnostics, or null after an error.</returns>
    private static FrontendResult? Compile(DiagnosticSink sink, string displayPath, SourceText source)
    {
        var tree = CSharpProgram.Parse(source, displayPath);
        if (FindExcessiveNesting(tree.GetRoot()) is { } nested)
        {
            sink.Error(
                DiagnosticCodes.ProgramTooComplex,
                $"the program is nested deeper than {MaxSyntaxDepth} syntax levels; split large expressions or statements",
                sink.ToSpan(nested.GetFirstToken().GetLocation()));
            return null;
        }

        var compilation = CSharpProgram.Create(tree);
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

        return SubsetValidation.Run(compilation, tree, sink) is { } valid
            ? Lower(entryPoint, new ProgramSymbols(compilation, valid.Types, valid.Bodies), new InstanceDiagnostics(compilation.GetSemanticModel(tree), sink), sink)
            : null;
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
        else if (entryPoint.Parameters.Length > 0 || entryPoint.ReturnType.SpecialType is not (SpecialType.System_Int32 or SpecialType.System_Void))
        {
            sink.Error(
                DiagnosticCodes.InvalidEntryPoint,
                "the entry point must be 'static int Main()' or 'static void Main()'",
                syntax.Identifier.GetLocation());
        }
    }

    /// <inheritdoc cref="Compile(DiagnosticSink, string, SourceText)"/>
    private static FrontendResult? Lower(IMethodSymbol entryPoint, ProgramSymbols symbols, InstanceDiagnostics instances, DiagnosticSink sink)
    {
        // Lowering a method adds the instances of generic methods that it calls.
        var methods = new List<MirMethod>();
        bool hasTooManyInstances = symbols.Effects.HasTooManyPatterns;
        LowerRemaining();

        // What follows only checks generic code. Nothing before it refers to it, so it can be dropped at the end.
        int methodCount = methods.Count;
        int classCount = symbols.Classes.Length;
        if (!hasTooManyInstances)
        {
            symbols.AddPlaceholders();
            do
            {
                LowerRemaining();
            }
            while (!hasTooManyInstances && symbols.AddExclusivePlaceholders());
        }

        instances.Report(symbols, methods);
        if (hasTooManyInstances)
        {
            sink.Error(
                DiagnosticCodes.ProgramTooComplex,
                $"the program uses generic types and methods with more than {ProgramSymbols.MaxInstances} combinations of type arguments",
                entryPoint.Locations[0]);
        }
        else
        {
            foreach (var type in symbols.LargeTypes)
            {
                sink.Error(
                    DiagnosticCodes.ProgramTooComplex,
                    $"type '{ProgramSymbols.NameOf(type)}' has more than {SubsetOperationValidator.MaxFields} fields, including those of structs inside it",
                    type.Locations[0]);
            }
        }

        if (sink.HasErrors)
        {
            return null;
        }

        void LowerRemaining()
        {
            while (methods.Count < symbols.Methods.Count && !hasTooManyInstances)
            {
                var (method, lendsExclusively) = symbols.Methods[methods.Count];
                var separate = sink.CreateSeparate();
                var id = new MethodId(methods.Count);
                methods.Add(MethodLowerer.Lower(method, symbols, separate, lendsExclusively));
                instances.AddRange(separate.Diagnostics.Select(d => d with { Method = id }));
                hasTooManyInstances = symbols.HasTooManyInstances;
            }
        }

        var lowered = new MirProgram(
            Unique(symbols.Classes, c => c.Name, (c, name) => c with { Name = name }),
            Unique(methods, m => m.Name, (m, name) => m with { Name = name }),
            symbols.GetMethod(entryPoint));
        var problems = MirVerifier.CheckLowered(lowered);
        if (!problems.IsEmpty)
        {
            throw new InvalidOperationException($"Lowering produced invalid MIR:\n{string.Join('\n', problems)}");
        }

        var program = ReferenceLiveness.Run(lowered);
        var ownership = OwnershipAnalysis.Run(program);
        var diagnostics = ownership.Diagnostics.AddRange(BorrowAnalysis.Run(program));
        instances.AddRange(diagnostics.IsEmpty ? NullAnalysis.Run(program) : diagnostics);
        instances.Report(symbols, lowered.Methods);
        if (sink.HasErrors || ownership.Program is not { } elaborated)
        {
            return null;
        }

        if (!MirVerifier.TryVerify(elaborated, out var verified, out var errors))
        {
            throw new InvalidOperationException($"Ownership elaboration produced invalid MIR:\n{string.Join('\n', errors)}");
        }

        if (methodCount == methods.Count && classCount == elaborated.Classes.Length)
        {
            return new FrontendResult([], verified);
        }

        var used = elaborated with { Methods = elaborated.Methods[..methodCount], Classes = elaborated.Classes[..classCount] };
        return MirVerifier.TryVerify(used, out verified, out errors)
            ? new FrontendResult([], verified) { OnlyChecked = [.. elaborated.Methods[methodCount..].Select(m => m.Name)] }
            : throw new InvalidOperationException($"The program depends on code that only checks generic code:\n{string.Join('\n', errors)}");
    }

    /// <summary>
    /// A program can declare a type or method with the full name of one of the library, such as <c>System.Math.Min</c>,
    /// and use both. Each then gets a number, in the order of first use.
    /// </summary>
    private static ImmutableArray<T> Unique<T>(IReadOnlyList<T> items, Func<T, string> name, Func<T, string, T> rename)
    {
        var counts = items.CountBy(name).ToDictionary(c => c.Key, c => c.Value);
        var seen = new Dictionary<string, int>();
        return [.. items.Select(item =>
        {
            string original = name(item);
            if (counts[original] == 1)
            {
                return item;
            }

            int number = seen[original] = seen.GetValueOrDefault(original) + 1;
            return rename(item, $"{original}#{number}");
        })];
    }
}

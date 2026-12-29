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
    public const LanguageVersion SourceLanguageVersion = LanguageVersion.CSharp15;

    public const string EntryPointClass = "Program";

    /// <summary>
    /// Deepest accepted syntax tree. The official compiler must accept every program that SafeSharp accepts, but it is
    /// limited by its stack and gives up at a depth that depends on the construct and on how busy the machine is. The
    /// lowest one observed is 500 levels, see ADR-0001.
    /// </summary>
    public const int MaxSyntaxDepth = 250;

    /// <summary>
    /// Most arrays inside each other in one type that the source writes, see ADR-0021. Where the official compiler puts type
    /// arguments into such a type, each level takes three times the time and memory of the one before: it does so for the element
    /// type and for both generic interfaces of the array.
    /// </summary>
    public const int MaxArrayLevels = 5;

    /// <summary>Ample for <see cref="MaxSyntaxDepth"/>, whatever the stack of the caller is.</summary>
    private const int AnalysisStackSize = 16 * 1024 * 1024;

    private static readonly UTF8Encoding StrictUtf8 = new(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true);

    /// <summary>A program of one file.</summary>
    public static FrontendResult Compile(string displayPath, byte[] source) => Compile([new SourceFile(displayPath, source)]);

    /// <summary>
    /// Compiles files into one program. Their order makes no difference, because this sorts them by path, see ADR-0032.
    /// Decodes like the official compiler, except that it does not fall back to the machine's ANSI code page: the same bytes would
    /// then be different programs on different machines.
    /// </summary>
    /// <param name="hasPlaces">Whether messages of failures of the program name the file and line, see ADR-0046.</param>
    public static FrontendResult Compile(IReadOnlyList<SourceFile> files, bool hasPlaces = true)
    {
        // With the same separator on every host. Types and methods get their numbers in the order of the declarations.
        files = [.. files.OrderBy(f => f.DisplayPath.Replace(Path.DirectorySeparatorChar, '/'), StringComparer.Ordinal)];
        var texts = new (string Path, SourceText Text)[files.Count];
        var sink = new DiagnosticSink([.. files.Select(f => f.DisplayPath)]);
        for (int i = 0; i < texts.Length; i++)
        {
            var (path, content) = files[i];
            try
            {
                // The array overload recognizes the same byte order marks as csc; the stream overload also accepts UTF-32.
                texts[i] = (path, SourceText.From(content, content.Length, StrictUtf8));
            }
            catch (DecoderFallbackException)
            {
                sink.Error(
                    DiagnosticCodes.InvalidSourceEncoding,
                    $"the source file '{path}' is not valid UTF-8 or UTF-16 text with a byte order mark; save it as UTF-8",
                    span: null);
            }
        }

        return sink.HasErrors ? new FrontendResult(sink.ToSorted(), Program: null) : Compile(texts, sink, hasPlaces);
    }

    public static FrontendResult Compile(string displayPath, string source) =>
        Compile([(displayPath, SourceText.From(source))], new DiagnosticSink(displayPath));

    /// <summary>
    /// What messages call the files: their paths from the folder that all of them have in common, so that nothing of the machine is in the
    /// program. The first folders of a long path are left out. A control character is replaced, because a message is one line.
    /// </summary>
    internal static ImmutableArray<MirSourceFile> NamesOf(IEnumerable<string> paths)
    {
        (string Path, string[] Parts)[] files = [.. paths.Select(p => (p, Path.GetFullPath(p).Split(Path.DirectorySeparatorChar)))];
        int common = 0;
        while (files.All(f => common < f.Parts.Length - 1 && f.Parts[common] == files[0].Parts[common]))
        {
            common++;
        }

        return [.. files.Select(f =>
        {
            string[] parts = [.. f.Parts.Select(p => string.Concat(p.Select(c => char.IsControl(c) ? '?' : c)))];
            int start = common == 0 && files.Length > 1 ? parts.Length - 1 : common; // On two drives.
            while (start < parts.Length - 1 && Encoding.UTF8.GetByteCount(string.Join('/', parts[start..])) > MirSourceFile.MaxNameLength)
            {
                start++;
            }

            string name = string.Join('/', parts[start..]);
            return new MirSourceFile(f.Path, Encoding.UTF8.GetByteCount(name) <= MirSourceFile.MaxNameLength ? name : "...");
        })];
    }

    private static FrontendResult Compile((string Path, SourceText Text)[] files, DiagnosticSink sink, bool hasPlaces = true)
    {
        (VerifiedMirProgram Program, ProgramContracts Contracts, string MainFile, CultureUse? CultureUse)? accepted = null;
        ExceptionDispatchInfo? failure = null;
        var thread = new Thread(
            () =>
            {
                try
                {
                    accepted = Compile(sink, files, hasPlaces);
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
        var (program, contracts, mainFile, cultureUse) = sink.HasErrors || accepted is null ? default : accepted.Value;
        return new FrontendResult(sink.ToSorted(), program) { Contracts = contracts, MainFile = mainFile, CultureUse = cultureUse };
    }

    private static (VerifiedMirProgram, ProgramContracts, string, CultureUse?)? Compile(DiagnosticSink sink, (string Path, SourceText Text)[] files, bool hasPlaces)
    {
        SyntaxTree[] trees = [.. files.Select(f => CSharpProgram.Parse(f.Text, f.Path))];
        foreach (var root in trees.Select(t => t.GetRoot()))
        {
            if (FindExcessiveNesting(root) is { } nested)
            {
                sink.Error(
                    DiagnosticCodes.ProgramTooComplex,
                    $"the program is nested deeper than {MaxSyntaxDepth} syntax levels; split large expressions or statements",
                    sink.ToSpan(nested.GetFirstToken().GetLocation()));
            }
            else if (root.DescendantNodes().OfType<ArrayTypeSyntax>().FirstOrDefault(a => ArrayLevels(a) > MaxArrayLevels) is { } array)
            {
                sink.Error(
                    DiagnosticCodes.ProgramTooComplex,
                    $"a type has more than {MaxArrayLevels} levels of arrays; put the inner ones into a class",
                    array.GetLocation());
            }
        }

        if (sink.HasErrors)
        {
            return null;
        }

        var compilation = CSharpProgram.Create(trees);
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

        if (SubsetValidation.Run(compilation, trees, sink) is not { } valid)
        {
            return null;
        }

        var symbols = new ProgramSymbols(compilation, valid.Types, valid.Bodies) { Files = hasPlaces ? NamesOf(files.Select(f => f.Path)) : [] };
        InterfaceContracts.Check(valid.Types, symbols.Effects, sink);
        if (sink.HasErrors)
        {
            return null;
        }

        return Lower(entryPoint, symbols, sink) is { } program
            ? (program, new ProgramContracts(symbols.Effects, valid.Types), entryPoint.Locations[0].SourceTree!.FilePath, CultureUse.FindFirst(valid, trees, sink))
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

    /// <summary>How many arrays an innermost element is in, also through type arguments: three for the <c>int[][]</c> in <c>List&lt;int[][]&gt;[]</c>.</summary>
    private static int ArrayLevels(ArrayTypeSyntax array) => array.AncestorsAndSelf()
        .TakeWhile(n => n is TypeSyntax or not (ExpressionSyntax or StatementSyntax or MemberDeclarationSyntax))
        .OfType<ArrayTypeSyntax>()
        .Sum(a => a.RankSpecifiers.Count);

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
        else if (entryPoint.Parameters is not ([] or [{ Type: IArrayTypeSymbol { NullableAnnotation: not NullableAnnotation.Annotated, ElementNullableAnnotation: not NullableAnnotation.Annotated } }]) || entryPoint.ReturnType.SpecialType is not (SpecialType.System_Int32 or SpecialType.System_Void))
        {
            sink.Error(
                DiagnosticCodes.InvalidEntryPoint,
                "the entry point must be 'static int Main()', 'static void Main()', or one of these with the parameter 'string[] args'",
                syntax.Identifier.GetLocation());
        }
    }

    /// <param name="symbols">Can already have methods that the program needs besides what its entry point calls.</param>
    internal static VerifiedMirProgram? Lower(IMethodSymbol entryPoint, ProgramSymbols symbols, DiagnosticSink sink)
    {
        var methods = LowerMethods(symbols, sink);
        if (symbols.ExceededLimit is { } what)
        {
            string user = symbols.CheckedMethod is { } generic ? $"the generic code of '{generic.ToDisplayString()}'" : "the program";
            sink.Error(DiagnosticCodes.ProgramTooComplex, $"{user} uses {what}", symbols.ExceededBy ?? (symbols.CheckedMethod ?? entryPoint).Locations[0]);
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

        var lowered = new MirProgram(
            Unique(symbols.Classes, c => c.Name, (c, name) => c with { Name = name }),
            Unique(methods, m => m.Name, (m, name) => m with { Name = name }),
            symbols.GetMethod(entryPoint))
        {
            Files = symbols.Files,
        };
        var problems = MirVerifier.CheckLowered(lowered);
        if (!problems.IsEmpty)
        {
            throw new InvalidOperationException($"Lowering produced invalid MIR:\n{string.Join('\n', problems)}");
        }

        var program = ReferenceLiveness.Run(lowered);
        var ownership = OwnershipAnalysis.Run(program);
        var diagnostics = OncePerVariable(ownership.Diagnostics).AddRange(WithoutRepetition(BorrowAnalysis.Run(program)));
        Report(diagnostics.IsEmpty ? NullAnalysis.Run(program) : diagnostics, symbols, sink);
        if (sink.HasErrors || ownership.Program is null)
        {
            return null;
        }

        // The methods that were only checked come last, and nothing before them refers to them.
        var native = ReferenceLiveness.Run(StringLending.Run(lowered with
        {
            Classes = [.. lowered.Classes[..symbols.Native.Classes].Select(c => c with { Implementers = symbols.NativeClasses[c.Id.Index].Implementers })],
            Methods = lowered.Methods[..symbols.Native.Methods],
        }));
        var lent = OwnershipAnalysis.Run(native);
        var found = lent.Diagnostics.AddRange(BorrowAnalysis.Run(native));
        if (!found.IsEmpty || lent.Program is not { } elaborated)
        {
            throw new InvalidOperationException($"Lending strings produced an invalid program:\n{string.Join('\n', found)}");
        }

        if (!MirVerifier.TryVerify(elaborated, out var verified, out var errors))
        {
            throw new InvalidOperationException($"Ownership elaboration produced invalid MIR:\n{string.Join('\n', errors)}");
        }

        return verified;
    }

    /// <summary>
    /// Lowers the native program and then the instances of generic methods that are only checked. Lowering a method adds the
    /// methods and instances that it calls.
    /// </summary>
    internal static List<MirMethod> LowerMethods(ProgramSymbols symbols, DiagnosticSink sink)
    {
        var methods = new List<MirMethod>();
        var found = new List<CompilerDiagnostic>();
        LowerRemaining();
        CompleteDispatch();
        symbols.IsWithinLimits(symbols.AddCheckedMethods);
        LowerRemaining();
        found.AddRange(symbols.FindConfusedPatterns());

        Report(found, symbols, sink);
        return methods;

        // What a call through an interface calls depends on the classes behind it, and their methods can put others there.
        void CompleteDispatch()
        {
            var known = new Dictionary<int, int>();
            bool isChanged;
            do
            {
                isChanged = false;
                for (int i = 0; i < methods.Count && methods.Count == symbols.Methods.Count; i++)
                {
                    if (symbols.Methods[i] is { Use: InstanceUse.Native, Receiver: { TypeKind: TypeKind.Interface } type } instance
                        && symbols.ImplementersOf(methods[i].Locals[1].Type.Referent.Class).Length is var count && known.GetValueOrDefault(i) != count)
                    {
                        known[i] = count;
                        isChanged = true;
                        int position = i;
                        symbols.IsWithinLimits(() => methods[position] = MethodLowerer.LowerDispatch(instance.Method, symbols, sink.Empty(), type));
                    }
                }

                LowerRemaining();
            }
            while (isChanged);
        }

        void LowerRemaining()
        {
            while (methods.Count < symbols.Methods.Count)
            {
                var instance = symbols.Methods[methods.Count];
                var (method, lendsExclusively, use, receiver) = instance;
                var own = sink.Empty();
                if (use != InstanceUse.Native)
                {
                    symbols.StartChecking(method);
                }

                var id = new MethodId(methods.Count);
                symbols.StartMethod(id);
                bool isComplete = symbols.IsWithinLimits(() =>
                {
                    methods.Add(StandardLibrary.IsForThreads(method) && use == InstanceUse.Native ? MethodLowerer.LowerForThreads(method, symbols, own)
                    : use == InstanceUse.Signature
                        || (use == InstanceUse.Native && receiver is { TypeKind: TypeKind.Interface }) // Its code is made later.
                    ? MethodLowerer.Declare(instance, symbols, own)
                    : MethodLowerer.Lower(instance, symbols, own));
                    symbols.CountSize(id, methods[^1]);
                });
                found.AddRange(own.ToSorted().Select(d => d with { Method = id }));
                if (!isComplete)
                {
                    return;
                }
            }
        }
    }

    /// <summary>
    /// An <c>out</c> argument assigns null to its variable and borrows it, so a loan of the variable conflicts with both. The
    /// error about the borrow says enough.
    /// </summary>
    private static IEnumerable<CompilerDiagnostic> WithoutRepetition(ImmutableArray<CompilerDiagnostic> diagnostics)
    {
        var borrows = diagnostics.Where(d => d.Code == DiagnosticCodes.ConflictingBorrow).Select(d => (d.Method, d.Span)).ToHashSet();
        return diagnostics.Where(d => d.Code != DiagnosticCodes.AccessWhileBorrowed || !borrows.Contains((d.Method, d.Span)));
    }

    /// <summary>A variable or field that has no value yet is one mistake, however often the method uses it.</summary>
    private static ImmutableArray<CompilerDiagnostic> OncePerVariable(ImmutableArray<CompilerDiagnostic> diagnostics)
    {
        var first = diagnostics.Where(d => d.Code == DiagnosticCodes.UnassignedField).GroupBy(d => (d.Method, d.Message))
            .Select(g => g.MinBy(d => (d.Span!.StartLine, d.Span.StartColumn))).ToHashSet(ReferenceEqualityComparer.Instance);
        return diagnostics.RemoveAll(d => d.Code == DiagnosticCodes.UnassignedField && !first.Contains(d));
    }

    /// <summary>
    /// Reports an error in generic code once, whatever it is used with. The instance in which each type parameter stands for
    /// itself has every error that another one can have, perhaps with another code, see ADR-0021. If only another one has an
    /// error, it is a bug of the compiler, so the message names the instance. A method with a loop over an iterator is also there twice, and
    /// what only the native version finds depends on the code of the iterator, see ADR-0053.
    /// </summary>
    internal static void Report(IEnumerable<CompilerDiagnostic> diagnostics, ProgramSymbols symbols, DiagnosticSink sink)
    {
        var known = new HashSet<(string, SourceSpan?)>();
        var places = new HashSet<SourceSpan?>();
        var invalid = new HashSet<ISymbol>(SymbolEqualityComparer.Default);
        foreach (var group in diagnostics.Select(Explain).GroupBy(d => symbols.StandsForItself(InstanceOf(d)) && !symbols.HasLoopCheck(d.Method!.Value)).OrderByDescending(g => g.Key))
        {
            foreach (var diagnostic in group)
            {
                if (group.Key)
                {
                    if (!known.Add((diagnostic.Code, diagnostic.Span)) && MethodEffects.IsDeclaration(MethodOf(diagnostic)))
                    {
                        continue; // Found for each type that uses the code of the interface.
                    }

                    places.Add(diagnostic.Span);
                    invalid.Add(MethodOf(diagnostic).OriginalDefinition);
                    sink.Add(diagnostic with { Method = null });
                }
                else if (!invalid.Contains(MethodOf(diagnostic).OriginalDefinition) && known.Add((diagnostic.Code, diagnostic.Span)))
                {
                    bool hasLoops = symbols.HasLoopCheck(diagnostic.Method!.Value);
                    if (hasLoops && places.Contains(diagnostic.Span))
                    {
                        continue; // In the code of an iterator, which was checked on its own.
                    }

                    // If the program exceeds a limit, generic code is not checked on its own.
                    string note = hasLoops || symbols.IsTooComplex ? "" : OnlyWith(InstanceOf(diagnostic));
                    sink.Add(diagnostic with { Method = null, Message = diagnostic.Message + note });
                }
            }
        }

        // Two loops at once are possible for a sequence that is not known, but not for one whose iterator changes something.
        static string OnlyWith(MethodInstance instance)
        {
            string[] iterators = [.. instance.Delegates.Where(d => Sequences.IsSequence(d.Type) && d.Method is not null).Select(d => $"'{d.Method!.ToDisplayString()}'").Distinct()];
            return iterators.Length > 0 ? $"; only with the sequence of {string.Join(" and ", iterators)}" : $"; only found in '{instance.Method.ToDisplayString()}'";
        }

        CompilerDiagnostic Explain(CompilerDiagnostic diagnostic) => InLambda(ExplainPattern(diagnostic with { Message = ProgramSymbols.OfElement(diagnostic.Message) + symbols.InsteadOfChange(diagnostic.Code, diagnostic.Message) }));

        // For the analyses of MIR, a lambda is a method, and what it captures are parameters.
        CompilerDiagnostic InLambda(CompilerDiagnostic diagnostic)
        {
            if (InstanceOf(diagnostic).Lambda is not { Lambda: not null } shape)
            {
                return diagnostic;
            }

            string message = diagnostic.Message.Replace("before the method returns", "before the lambda returns", StringComparison.Ordinal);
            if (diagnostic.Code == DiagnosticCodes.MayBeNull && shape.NameOfCaptured(message) is { } name)
            {
                message = message.Replace("compare it with null before", $"compare it with null in the lambda before, because a test outside says nothing about '{name}' when the lambda runs", StringComparison.Ordinal);
            }

            return diagnostic with { Message = message };
        }

        // An analysis of MIR does not know which use made a pattern take its union apart.
        CompilerDiagnostic ExplainPattern(CompilerDiagnostic diagnostic) => diagnostic.MovedAt is { } movedAt && symbols.Effects.Find(MethodOf(diagnostic)) is { } effects
            ? diagnostic with { Message = effects.Explain(diagnostic.Code, diagnostic.Message, movedAt, o => sink.ToSpan(o.Syntax.GetLocation())), MovedAt = null }
            : diagnostic;

        IMethodSymbol MethodOf(CompilerDiagnostic diagnostic) => InstanceOf(diagnostic).Method;

        MethodInstance InstanceOf(CompilerDiagnostic diagnostic) =>
            symbols.Methods[(diagnostic.Method ?? throw new InvalidOperationException($"No method for {diagnostic}.")).Index];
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

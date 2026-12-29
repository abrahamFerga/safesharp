using System.Collections.Immutable;
using System.Globalization;
using Microsoft.CodeAnalysis;
using SafeSharp.IR;
using Severity = SafeSharp.IR.DiagnosticSeverity;

namespace SafeSharp.Frontend.Roslyn;

/// <param name="files">The paths of the source files, in the order of their diagnostics.</param>
internal sealed class DiagnosticSink(params string[] files)
{
    private readonly List<CompilerDiagnostic> _diagnostics = [];

    public bool HasErrors { get; private set; }

    public int Count => _diagnostics.Count;

    /// <summary>One for the same files, without any diagnostics.</summary>
    public DiagnosticSink Empty() => new(files);

    public void Error(string code, string message, Location location) => Error(code, message, ToSpan(location));

    public void Error(string code, string message, SourceSpan? span)
    {
        HasErrors = true;
        _diagnostics.Add(new CompilerDiagnostic(code, Severity.Error, message, span));
    }

    /// <summary>Reports valid C# that is outside the subset.</summary>
    public void Unsupported(string what, Location location) =>
        Error(DiagnosticCodes.UnsupportedFeature, $"not supported: {what}", location);

    public void UnverifiedCall(ISymbol member, Location location) => Error(
        DiagnosticCodes.UnverifiedCall,
        $"'{member.ToDisplayString()}' is not one of the members of the .NET library that SafeSharp supports"
            + (IsOfLinq(member) ? "; LINQ is not supported, so write a loop, or an iterator with 'yield return'" : "")
            + (member.ContainingNamespace?.ToDisplayString().StartsWith("System.Net", StringComparison.Ordinal) == true
                ? "; use SafeSharp.Connection and SafeSharp.Listener, with an IPv4 address: there are no names of computers and no encryption" : "")
            + (NeedsCulture(member) ? "; use the one without a culture or format provider, which always means the invariant culture in a native program" : "")
            + (member is IMethodSymbol { Name: "Sort", Parameters: [.., { Type.Name: "IComparer" }] } ? "; use the one without a comparer, which compares strings by their UTF-16 units" : "")
            + (member.ContainingNamespace?.ToDisplayString().StartsWith("System.Collections", StringComparison.Ordinal) == true && member.ContainingType.TypeKind == TypeKind.Interface ? "; only 'foreach' goes through a sequence" : "")
            + (IsOfString(member) ? HintForSeveral(member) : "")
            + (member is IMethodSymbol { ContainingType.Name: "Console" or "TextWriter", Parameters: [{ Type.Name: "ReadOnlySpan" }] } ? "; write its 'ToString()'" : "")
            + (member.Name == nameof(IDisposable.Dispose) && SubsetTypes.IsResource(member.ContainingType) ? "; only 'using' closes a resource, so that nothing can use it afterwards" : ""),
        location);

    private static bool IsOfString(ISymbol member) => member.ContainingType?.SpecialType == SpecialType.System_String;

    /// <summary>For the methods of strings that take several values. The one without any means white space, and is one of them.</summary>
    private static string HintForSeveral(ISymbol member) => member switch
    {
        _ when NeedsCulture(member) => "",
        IMethodSymbol { Name: "Split" } => "; it needs exactly one separator, a 'char' or a string, as in 'Split(' ', StringSplitOptions.RemoveEmptyEntries)'; replace the others by this one before",
        IMethodSymbol { Name: "Trim" or "TrimStart" or "TrimEnd" } => "; it can remove white space or one 'char'; for several, look for both ends in a loop and use 'Substring'",
        IMethodSymbol { Name: "Join" or "Concat" } => "; pass an array or 'List' of strings, such as 'new string[] { a, b }'",
        _ => "",
    };

    private static bool NeedsCulture(ISymbol member) => member is IMethodSymbol method && method.Parameters.Any(p => p.Type.Name is "CultureInfo" or "IFormatProvider");

    public static bool IsOfLinq(ISymbol member) => member.ContainingNamespace?.ToDisplayString() == "System.Linq";

    /// <inheritdoc cref="SubsetTypes.FindOtherConstraint"/>
    public void OtherConstraint((ITypeSymbol Argument, ITypeSymbol Constraint) found, Location location) => Error(
        DiagnosticCodes.MayBeNull,
        $"'{ProgramSymbols.NameOf(found.Argument)}' does not implement '{ProgramSymbols.NameOf(found.Constraint)}', only an interface that differs in what can be null",
        location);

    public void Add(CompilerDiagnostic diagnostic)
    {
        HasErrors |= diagnostic.Severity == Severity.Error;
        _diagnostics.Add(diagnostic);
    }

    /// <summary>Forwards errors and warnings of the official C# compiler under their own code.</summary>
    public void Add(Diagnostic diagnostic)
    {
        bool isError = diagnostic.Severity == Microsoft.CodeAnalysis.DiagnosticSeverity.Error;
        if (!isError && (diagnostic.IsSuppressed || diagnostic.Severity != Microsoft.CodeAnalysis.DiagnosticSeverity.Warning))
        {
            return;
        }

        HasErrors |= isError;
        _diagnostics.Add(new CompilerDiagnostic(
            diagnostic.Id,
            isError ? Severity.Error : Severity.Warning,
            diagnostic.GetMessage(CultureInfo.InvariantCulture),
            ToSpan(diagnostic.Location)));
    }

    public SourceSpan? ToSpan(Location location)
    {
        if (!location.IsInSource)
        {
            return null;
        }

        var place = location.GetLineSpan();
        var span = place.Span;
        return new SourceSpan(
            place.Path,
            span.Start.Line + 1,
            span.Start.Character + 1,
            span.End.Line + 1,
            span.End.Character + 1);
    }

    /// <summary>Source order, file by file, independent of the order in which analysis stages ran.</summary>
    public ImmutableArray<CompilerDiagnostic> ToSorted() =>
        [.. _diagnostics
            .OrderBy(d => d.Span is { } span ? Array.IndexOf(files, span.File) : -1)
            .ThenBy(d => d.Span?.StartLine ?? 0)
            .ThenBy(d => d.Span?.StartColumn ?? 0)
            .ThenBy(d => d.Code, StringComparer.Ordinal)
            .ThenBy(d => d.Message, StringComparer.Ordinal)
            .Distinct()];
}

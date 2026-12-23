namespace SafeSharp.IR;

/// <summary>A 1-based, end-exclusive source range.</summary>
public sealed record SourceSpan(string File, int StartLine, int StartColumn, int EndLine, int EndColumn)
{
    public override string ToString() => $"{File}({StartLine},{StartColumn},{EndLine},{EndColumn})";
}

public enum DiagnosticSeverity
{
    Warning,
    Error,
}

public sealed record CompilerDiagnostic(string Code, DiagnosticSeverity Severity, string Message, SourceSpan? Span)
{
    /// <summary>
    /// The method in which an analysis found the problem. Generic code has several methods for one place in the source, and
    /// the frontend decides which of them it reports, see ADR-0021. Null in the result of a compilation.
    /// </summary>
    public MethodId? Method { get; init; }
}

/// <summary>
/// Stable diagnostic codes, documented in docs/diagnostics.md. Diagnostics produced by the official C# compiler
/// keep their own CSxxxx code.
/// </summary>
public static class DiagnosticCodes
{
    public const string SourceUnavailable = "SS001";
    public const string InvalidSourceEncoding = "SS002";
    public const string UnsupportedFeature = "SS100";
    public const string InvalidEntryPoint = "SS101";
    public const string ProgramTooComplex = "SS103";
    public const string UseAfterMove = "SS200";
    public const string MoveWhileBorrowed = "SS201";
    public const string ConflictingBorrow = "SS202";
    public const string EscapingReference = "SS203";
    public const string MaybeMoved = "SS204";
    public const string UnverifiedCall = "SS206";
    public const string AccessWhileBorrowed = "SS208";
    public const string SharedMutation = "SS209";
    public const string MoveOutOfBorrow = "SS210";
    public const string UnassignedField = "SS211";
    public const string MayBeNull = "SS212";
    public const string BackendError = "SS300";
    public const string InternalError = "SS900";
}

using System.Collections.Immutable;
using SafeSharp.IR;

namespace SafeSharp.Frontend.Roslyn;

/// <summary><see cref="Program"/> is non-null exactly when there are no error diagnostics.</summary>
public sealed record FrontendResult(ImmutableArray<CompilerDiagnostic> Diagnostics, VerifiedMirProgram? Program)
{
    /// <summary>The names of the methods that only check generic code, and are not in the program, see ADR-0021. For tests.</summary>
    internal ImmutableArray<string> OnlyChecked { get; init; } = [];
}

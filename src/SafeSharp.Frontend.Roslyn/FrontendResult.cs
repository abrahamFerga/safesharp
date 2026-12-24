using System.Collections.Immutable;
using SafeSharp.IR;

namespace SafeSharp.Frontend.Roslyn;

/// <summary><see cref="Program"/> is non-null exactly when there are no error diagnostics.</summary>
public sealed record FrontendResult(ImmutableArray<CompilerDiagnostic> Diagnostics, VerifiedMirProgram? Program)
{
    /// <summary>What the compiler inferred about the methods of the program. Null exactly when <see cref="Program"/> is.</summary>
    public ProgramContracts? Contracts { get; init; }
}

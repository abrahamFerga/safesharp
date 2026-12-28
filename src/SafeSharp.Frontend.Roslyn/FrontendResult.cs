using System.Collections.Immutable;
using SafeSharp.IR;

namespace SafeSharp.Frontend.Roslyn;

/// <summary><see cref="Program"/> is non-null exactly when there are no error diagnostics.</summary>
public sealed record FrontendResult(ImmutableArray<CompilerDiagnostic> Diagnostics, VerifiedMirProgram? Program)
{
    /// <summary>The display path of the file with the entry point. Null exactly when <see cref="Program"/> is.</summary>
    public string? MainFile { get; init; }

    /// <summary>The first thing in the program that depends on the culture on .NET, or null.</summary>
    public CultureUse? CultureUse { get; init; }

    /// <summary>What the compiler inferred about the methods of the program. Null exactly when <see cref="Program"/> is.</summary>
    public ProgramContracts? Contracts { get; init; }
}

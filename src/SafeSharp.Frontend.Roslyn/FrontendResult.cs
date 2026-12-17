using System.Collections.Immutable;
using SafeSharp.IR;

namespace SafeSharp.Frontend.Roslyn;

/// <summary><see cref="Program"/> is non-null exactly when there are no error diagnostics.</summary>
public sealed record FrontendResult(ImmutableArray<CompilerDiagnostic> Diagnostics, VerifiedMirProgram? Program);

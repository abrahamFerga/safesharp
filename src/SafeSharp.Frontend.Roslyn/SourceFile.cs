namespace SafeSharp.Frontend.Roslyn;

/// <summary>One file of a program, see ADR-0032.</summary>
/// <param name="DisplayPath">How diagnostics name it. No other file of the program has the same.</param>
/// <param name="Content">The bytes of the file, whose encoding is not known yet.</param>
public sealed record SourceFile(string DisplayPath, byte[] Content);

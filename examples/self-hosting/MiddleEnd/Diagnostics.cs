using System;
using System.Collections.Generic;

namespace SafeSharp.MiddleEnd;

internal struct Diagnostic
{
    public string? Code;
    public string? Message;
    public int Method;
    public int Span;
}

// What the diagnostics of the analyses are called in the compiler.
internal static class Codes
{
    public const string UseAfterMove = "SS200";
    public const string MoveWhileBorrowed = "SS201";
    public const string ConflictingBorrow = "SS202";
    public const string EscapingReference = "SS203";
    public const string MaybeMoved = "SS204";
    public const string AccessWhileBorrowed = "SS208";
    public const string MoveOutOfBorrow = "SS210";
    public const string UnassignedField = "SS211";
    public const string MayBeNull = "SS212";
    public const string OpenResource = "SS214";

    public static void Print(in Mir mir, in List<Diagnostic> diagnostics)
    {
        foreach (var diagnostic in diagnostics)
        {
            Console.Write($"{diagnostic.Code} {diagnostic.Method} ");
            if (diagnostic.Span >= 0)
            {
                var span = mir.Spans[diagnostic.Span];
                Console.Write($"{mir.Strings[span.File]}({span.StartLine},{span.StartColumn},{span.EndLine},{span.EndColumn})");
            }

            Console.Write($": {diagnostic.Message}\n");
        }
    }
}

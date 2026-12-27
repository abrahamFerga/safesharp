using System;

namespace SafeSharp.MiddleEnd;

// The middle end of the compiler, written in SafeSharp (ADR-0041). Its input is the number of programs, and for each of them a
// command and the program in MIR, which the compiler wrote. After the results of each program comes a line with "end".
// MiddleEndTests compares the results with those of the compiler.
internal static class Program
{
    private static int Main()
    {
        var input = new Input();
        int programs = input.ReadBelow(int.MaxValue);
        bool isComplete = programs > 0 || input.IsAtEnd();
        for (int i = 0; i < programs; i++)
        {
            var command = (Command)input.ReadBelow(6);
            string sourceName = "";
            bool isWindows = false;
            if (command is Command.Emit or Command.Compile)
            {
                isWindows = input.ReadBool();
                sourceName = input.ReadText();
            }

            var reader = new MirReader(input);
            reader.Read();
            input = reader.Rest;

            // What follows the last program makes the whole input wrong, so it has to be known before the result.
            isComplete = !input.HasFailed && (i < programs - 1 || input.IsAtEnd());
            if (!isComplete)
            {
                break;
            }

            Run(command, reader.Give(), sourceName, isWindows);
            Console.Write("end\n");
        }

        if (!isComplete)
        {
            Console.Write("malformed\n");
            return 2;
        }

        return 0;
    }

    private static void Run(Command command, Mir program, string sourceName, bool isWindows)
    {
        switch (command)
        {
            case Command.Copy:
                new MirWriter().Write(in program);
                break;
            case Command.VerifyLowered:
                Verify(program, false);
                break;
            case Command.VerifyElaborated:
                Verify(program, true);
                break;
            case Command.Analyze:
                var analyzed = Analyze(program);
                if (analyzed != null)
                {
                    new MirWriter().Write(in analyzed);
                }

                break;
            case Command.Emit:
                Emit(program, sourceName, isWindows);
                break;
            case Command.Compile:
                Compile(program, sourceName, isWindows);
                break;
        }
    }

    private static void Emit(Mir program, string sourceName, bool isWindows)
    {
        program.FindSharedValues();
        Console.Write(new Emitter(program, sourceName, isWindows).Emit());
    }

    private static void Compile(Mir program, string sourceName, bool isWindows)
    {
        var lowered = Verify(program, false);
        if (lowered == null)
        {
            return;
        }

        var analyzed = Analyze(lowered);
        if (analyzed == null)
        {
            return;
        }

        var verified = Verify(analyzed, true);
        if (verified != null)
        {
            Emit(verified, sourceName, isWindows);
        }
    }

    // Writes what the analyses report, or returns the program that goes to the backend.
    private static Mir? Analyze(Mir program)
    {
        program.FindSharedValues();
        var liveness = new ReferenceLiveness();
        liveness.Take(program);
        liveness.Run();

        var ownership = new OwnershipAnalysis();
        ownership.Take(liveness.Give());
        ownership.Run();
        int errors = ownership.Diagnostics.Count;
        var analyzed = ownership.Give();
        Codes.Print(in analyzed, in ownership.Diagnostics);

        var borrows = new BorrowAnalysis();
        borrows.Take(analyzed);
        borrows.Run();
        errors += borrows.Diagnostics.Count;
        var borrowed = borrows.Give();
        Codes.Print(in borrowed, in borrows.Diagnostics);
        if (errors > 0)
        {
            return null;
        }

        var nulls = new NullAnalysis();
        nulls.Take(borrowed);
        nulls.Run();
        var checkedProgram = nulls.Give();
        Codes.Print(in checkedProgram, in nulls.Diagnostics);
        if (nulls.Diagnostics.Count > 0)
        {
            return null;
        }

        ownership.StoreMethods(ref checkedProgram);
        return checkedProgram;
    }

    // Writes each error on a line, or returns the program.
    private static Mir? Verify(Mir program, bool isElaborated)
    {
        var verifier = new Verifier(isElaborated);
        verifier.Take(program);
        verifier.Run();
        foreach (string error in verifier.Errors)
        {
            Console.Write(error);
            Console.Write('\n');
        }

        return verifier.Errors.Count == 0 ? verifier.Give() : null;
    }
}

internal enum Command
{
    // Writes the program again.
    Copy,

    // Write what is wrong with the program, as MirVerifier.CheckLowered and TryVerify do.
    VerifyLowered,
    VerifyElaborated,

    // Runs the analyses, and writes what they report or the elaborated program.
    Analyze,

    // Writes the LLVM IR of an elaborated program. In front of it come 1 for Windows or 0 for Linux, and the name of the source.
    Emit,

    // All of it: verifies the lowered program, analyzes it, verifies the result and writes the LLVM IR, as the compiler does.
    // The input is the one of Emit.
    Compile,
}

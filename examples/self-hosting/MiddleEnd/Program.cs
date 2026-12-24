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
        for (int i = 0; i < programs; i++)
        {
            var command = (Command)input.ReadBelow(5);
            string sourceName = "";
            bool isWindows = false;
            if (command == Command.Emit)
            {
                isWindows = input.ReadBool();
                sourceName = input.ReadText();
            }

            var reader = new MirReader(input);
            reader.Read();
            input = reader.Rest;
            if (input.HasFailed)
            {
                break;
            }

            Run(command, reader.Give(), sourceName, isWindows);
            Console.Write("end\n");
        }

        if (!input.IsAtEnd())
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
                Analyze(program);
                break;
            case Command.Emit:
                program.FindSharedValues();
                Console.Write(new Emitter(program, sourceName, isWindows).Emit());
                break;
        }
    }

    // Writes what the analyses report, or the program that goes to the backend.
    private static void Analyze(Mir program)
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
            return;
        }

        var nulls = new NullAnalysis();
        nulls.Take(borrowed);
        nulls.Run();
        var checkedProgram = nulls.Give();
        Codes.Print(in checkedProgram, in nulls.Diagnostics);
        if (nulls.Diagnostics.Count == 0)
        {
            ownership.StoreMethods(ref checkedProgram);
            new MirWriter().Write(in checkedProgram);
        }
    }

    // Writes each error on a line.
    private static bool Verify(Mir program, bool isElaborated)
    {
        var verifier = new Verifier(isElaborated);
        verifier.Take(program);
        verifier.Run();
        foreach (string error in verifier.Errors)
        {
            Console.Write(error);
            Console.Write('\n');
        }

        return verifier.Errors.Count == 0;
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
}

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
            var command = (Command)input.ReadBelow(1);
            var reader = new MirReader(input);
            reader.Read();
            input = reader.Rest;
            if (input.HasFailed)
            {
                break;
            }

            Run(command, ref reader.Program);
            Console.Write("end\n");
        }

        if (!input.IsAtEnd())
        {
            Console.Write("malformed\n");
            return 2;
        }

        return 0;
    }

    private static void Run(Command command, ref Mir mir)
    {
        switch (command)
        {
            case Command.Copy:
                new MirWriter().Write(in mir);
                break;
        }
    }
}

internal enum Command
{
    // Writes the program again.
    Copy,
}

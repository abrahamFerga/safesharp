using System;

namespace JsonFormat;

// Reads one JSON value from the standard input and writes it formatted. If the input is not valid JSON, it writes one
// line with the place and the reason instead. README.md next to this folder says what the tool does in each case.
internal static class Program
{
    private const int Success = 0;
    private const int InvalidInput = 1;

    private static int Main()
    {
        var parser = new Parser(new Input());
        var value = parser.Parse();
        if (value == null)
        {
            var error = parser.Error;
            Console.WriteLine($"error: line {error.Position.Line}, column {error.Position.Column}: {error.Message}");
            return InvalidInput;
        }

        var writer = new Writer();
        writer.Write(in value);
        Console.WriteLine(writer.Text);
        return Success;
    }
}

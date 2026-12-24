using System;

namespace JsonFormat;

// The standard input. The API in examples/v02 has another class with this name, for a text in memory.
internal sealed class Input
{
    // Without its line end. Null at the end of the input.
    public string? NextLine()
    {
        return Console.ReadLine();
    }
}

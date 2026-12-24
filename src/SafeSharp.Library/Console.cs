using System.Text;
using SafeSharp.Library;

namespace System;

/// <summary>ADR-0033. The compiler and the runtime implement the other members, see ADR-0011.</summary>
public static class Console
{
    /// <summary>A line ends with \n, \r or \r\n. Null only if the input was at its end before.</summary>
    public static string? ReadLine()
    {
        Input.LockInput();
        int next = Input.Read();
        if (next < 0)
        {
            Input.UnlockInput();
            return null;
        }

        var line = new StringBuilder();
        while (next >= 0 && next != '\n' && next != '\r')
        {
            line.Append((char)next);
            next = Input.Read();
        }

        if (next == '\r' && Input.Peek() == '\n')
        {
            Input.Read();
        }

        Input.UnlockInput();
        return line.ToString(0, line.Length); // The library cannot call its own overrides.
    }
}

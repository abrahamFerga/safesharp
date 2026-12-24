using System;
using System.Text;

namespace Ledger;

internal static class Input
{
    // Null at the end of the input.
    public static string? ReadLine()
    {
        int c = Console.Read();
        if (c < 0)
        {
            return null;
        }

        var line = new StringBuilder();
        while (c >= 0 && c != '\n')
        {
            if (c != '\r')
            {
                line.Append((char)c);
            }

            c = Console.Read();
        }

        return line.ToString();
    }
}

// The words of a line, one after the other, and "" at its end.
internal sealed class Words
{
    private readonly string _line;
    private int _position;

    public Words(string line)
    {
        _line = line;
    }

    public string Next()
    {
        while (_position < _line.Length && _line[_position] == ' ')
        {
            _position++;
        }

        int start = _position;
        while (_position < _line.Length && _line[_position] != ' ')
        {
            _position++;
        }

        return _line.Substring(start, _position - start);
    }

    // A word that is not a number from 1 to 99,999,999 is 0, which no account pays.
    public int NextNumber()
    {
        string word = Next();
        int value = 0;
        foreach (char c in word)
        {
            if (c < '0' || c > '9' || value > 9999999)
            {
                return 0;
            }

            value = value * 10 + (c - '0');
        }

        return value;
    }
}

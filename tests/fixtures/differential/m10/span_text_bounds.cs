using System;

sealed class Reader
{
    private string _text = "abcd";
    private int _at;

    private int Column { get { return _at; } set { _text = "column" + value; _at = value; } }

    public ReadOnlySpan<char> From(int start) => _text.AsSpan(Math.Min(start, _text.Length));

    public ReadOnlySpan<char> Until(int end) => _text.AsSpan(0, end > _text.Length ? _text.Length : end);

    public ReadOnlySpan<char> Next() => _text.AsSpan(_at++, 1);

    public ReadOnlySpan<char> After(char separator) => _text.AsSpan(_text.IndexOf(separator) + 1);

    public ReadOnlySpan<char> Rest() => _text.AsSpan(Limit(_at));

    private int Limit(int n) => n > _text.Length ? _text.Length : n;

    // C# has loaded the old text before each of these changes it.
    private int Change()
    {
        _text = "new" + _at++;
        return 1;
    }

    public void PrintOld()
    {
        Program.Print(_text.AsSpan(Change()));
        Program.Print(_text.AsSpan(Change(), Change()));
        _at = 0;
        Program.Print(_text.AsSpan(Column++));
        Program.Print(_text.AsSpan(Column += 1));
        Program.Print(_text);
    }
}

static class Program
{
    public static void Print(ReadOnlySpan<char> span) => Console.WriteLine($"<{span.ToString()}>");

    private static int Number(int n)
    {
        Console.Write($"{n}: ");
        return n;
    }

    private static ReadOnlySpan<char> Start(in string text, int length) => text.AsSpan(0, Math.Min(length, text.Length));

    private static int Longer(ref string text)
    {
        text = "z" + text;
        return 1;
    }

    static int Main()
    {
        var reader = new Reader();
        Print(reader.From(2));
        Print(reader.From(99));
        Print(reader.Until(3));
        Print(reader.Next());
        Print(reader.Next());
        Print(reader.Rest());
        Print(reader.After('c'));
        reader.PrintOld();

        string text = "xy" + Number(1);
        Print(Start(in text, 2));
        Print(text.AsSpan(Number(1), Number(2)));
        Print(text.AsSpan(Longer(ref text)));
        Print(text.AsSpan(Longer(ref text), Longer(ref text)));
        Print(text);

        // The bounds do not end the loan of the variable.
        ReadOnlySpan<char> part = default;
        int i = 0;
        while (i < 3)
        {
            part = text.AsSpan(i++, 1);
            Print(part);
        }

        part = text.AsSpan(i -= 2);
        Print(part);

        string? found = Number(3) == 3 ? "found" : null;
        if (found != null)
        {
            part = found.AsSpan(Math.Min(i, found.Length), Number(2));
            Print(part);
        }

        return 0;
    }
}

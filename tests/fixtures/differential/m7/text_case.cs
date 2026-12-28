using System;

static class Program
{
    static void Main()
    {
        string text = "Straße İıſK été Ǆ ǅ \ud801\udc28\ud801\udc00 \ud801 " + 1;
        Print(text.ToUpper());
        Print(text.ToLower());
        Print(text.ToUpperInvariant());
        Print(text.ToLowerInvariant());
        Print("already".ToLower() + "".ToUpper());

        // All characters, as one number each.
        uint upper = 0;
        uint lower = 0;
        uint kinds = 0;
        for (int i = 0; i < 65536; i++)
        {
            char c = (char)i;
            upper = upper * 31 + char.ToUpperInvariant(c) + char.ToUpper(c);
            lower = lower * 31 + char.ToLowerInvariant(c) + char.ToLower(c);
            kinds = kinds * 31
                + (char.IsLetter(c) ? 1u : 0) + (char.IsDigit(c) ? 2u : 0) + (char.IsLetterOrDigit(c) ? 4u : 0) + (char.IsWhiteSpace(c) ? 8u : 0)
                + (char.IsUpper(c) ? 16u : 0) + (char.IsLower(c) ? 32u : 0) + (char.IsNumber(c) ? 64u : 0) + (char.IsPunctuation(c) ? 128u : 0)
                + (char.IsSymbol(c) ? 256u : 0) + (char.IsControl(c) ? 512u : 0) + (char.IsSurrogate(c) ? 1024u : 0) + (char.IsHighSurrogate(c) ? 2048u : 0)
                + (char.IsLowSurrogate(c) ? 4096u : 0);
        }

        Console.WriteLine($"{upper} {lower} {kinds}");
        foreach (char c in "aZ5fG_\u0130\u0665")
        {
            Console.Write($"{char.IsAscii(c)}{char.IsAsciiDigit(c)}{char.IsAsciiLetter(c)}{char.IsAsciiLetterLower(c)}{char.IsAsciiLetterUpper(c)}{char.IsAsciiLetterOrDigit(c)}");
            Console.WriteLine($"{char.IsAsciiHexDigit(c)}{char.IsAsciiHexDigitLower(c)}{char.IsAsciiHexDigitUpper(c)}{char.IsBetween(c, 'a', 'z')} {c.CompareTo('a')} {c.Equals('a')}");
        }
    }

    static void Print(string text)
    {
        foreach (char c in text)
        {
            Console.Write((int)c);
            Console.Write(' ');
        }

        Console.WriteLine();
    }
}

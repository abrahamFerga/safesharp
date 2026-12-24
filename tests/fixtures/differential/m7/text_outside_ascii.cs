using System;
using System.Text;

static class Program
{
    const string Known = "gr\u00FC\u00DFe";

    static int Letters(string s)
    {
        int n = 0;
        foreach (char c in s)
        {
            n += c switch { 'ä' or 'ö' or 'ü' or 'ß' => 1, >= '\u4E00' and <= '\u9FFF' => 10, >= '\uD800' and <= '\uDFFF' => 100, _ => 0 };
        }

        return n;
    }

    static int Main()
    {
        Console.WriteLine("größe € 漢字 😀");
        Console.WriteLine($"{"größe".Length} {"漢字".Length} {"😀".Length} {Known == "grüße"} {(int)"€"[0]}");
        string? line = Console.ReadLine();
        while (line != null)
        {
            var turned = new StringBuilder();
            for (int i = line.Length - 1; i >= 0; i--)
            {
                turned.Append(line[i]); // Halves of a pair are in the wrong order then.
            }

            Console.WriteLine($"{line}|{turned.ToString()}|{line.Length} {Letters(line)} {line switch { "äöü" => "umlauts", "\uFEFFx" => "mark", _ => "other" }}");
            line = Console.ReadLine();
        }

        Console.Write("half: \uD83D");
        Console.Write('\uDE00');
        Console.WriteLine("\uDE00");
        return Letters("äh漢😀") % 100;
    }
}

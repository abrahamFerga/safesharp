using System;

static class Program
{
    static void Show(string text, string value)
    {
        Console.WriteLine($"[{text}] [{value}] {text.StartsWith(value)} {text.EndsWith(value)} {text.Contains(value)} {text.IndexOf(value)} {text.LastIndexOf(value)}");
        for (int i = 0; i <= text.Length; i++)
        {
            Console.Write($"{text.IndexOf(value, i)}/{text.LastIndexOf(value, i)} ");
        }

        Console.WriteLine();
    }

    static void Main()
    {
        string n = "n" + 1;
        Show("", "");
        Show("", "a");
        Show("banana" + n, "an");
        Show("banana" + n, "banana" + n);
        Show("banana", "banana" + n);
        Show("aaa", "aa");
        Show("a\0b", "\0");
        Show("a\u00adb", "\u00ad");
        string text = "one,two,,three" + n;
        Console.WriteLine($"{text.IndexOf(',')} {text.IndexOf(',', 4)} {text.IndexOf(',', 4, 3)} {text.IndexOf(',', text.Length)} {text.LastIndexOf(',')} {text.LastIndexOf(',', 7)} {text.IndexOf('?')} {text.LastIndexOf('?')}");
        Console.WriteLine($"{text.StartsWith('o')} {text.EndsWith('1')} {text.Contains('w')} {"".StartsWith('o')} {"".EndsWith('o')} {"".Contains('o')} {"".LastIndexOf('o', 99)}");
        StringComparison[] comparisons = { StringComparison.CurrentCulture, StringComparison.CurrentCultureIgnoreCase, StringComparison.InvariantCulture, StringComparison.InvariantCultureIgnoreCase, StringComparison.Ordinal, StringComparison.OrdinalIgnoreCase };
        foreach (var c in comparisons)
        {
            string name = "Straße ÉTÉ \ud801\udc28 " + n;
            Console.WriteLine($"{name.StartsWith("STRA", c)} {name.EndsWith("N1", c)} {name.Contains("été", c)} {name.IndexOf("\ud801\udc00", c)} {name.LastIndexOf("T", c)} {name.IndexOf("e", 5, c)} {name.LastIndexOf("t", 5, c)} {name.Equals(name.ToUpper(), c)} {string.Equals(null, null, c)} {string.Equals(name, null, c)}");
        }

        // The object is evaluated before the argument, and stays what it was.
        string s = "first" + n;
        Console.WriteLine(s.IndexOf(s = "st"));
        Console.WriteLine(s);
        string[] parts = { "x" + n, "y" };
        int i = 0;
        Console.WriteLine(parts[i++].EndsWith(parts[i--]) + " " + i);
    }
}

using System;

static class Program
{
    static void Show(in string[] parts)
    {
        Console.Write(parts.Length);
        foreach (string part in parts)
        {
            Console.Write($"[{part}]");
        }

        Console.WriteLine();
    }

    static void ShowNew(string[] parts) => Show(in parts);

    static string? None(int n) => n > 0 ? null : "x";

    static void Main()
    {
        int n = 1;
        string text = " a , b,,  ,c" + n + " ";
        ShowNew(text.Split(','));
        ShowNew(text.Split(',', StringSplitOptions.RemoveEmptyEntries));
        ShowNew(text.Split(',', StringSplitOptions.TrimEntries));
        ShowNew(text.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries));
        for (int count = 0; count < 7; count++)
        {
            ShowNew(text.Split(',', count));
            ShowNew(text.Split(',', count, StringSplitOptions.RemoveEmptyEntries));
            ShowNew(text.Split(',', count, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries));
        }

        ShowNew("".Split(','));
        ShowNew("".Split(',', StringSplitOptions.RemoveEmptyEntries));
        ShowNew("a--b--".Split("--"));
        ShowNew("a--b--".Split("--", 2));
        ShowNew("a--b--".Split(""));
        ShowNew(" a ".Split(None(n), StringSplitOptions.TrimEntries));

        // Each piece is a string of its own, and the array is an ordinary one.
        string[] words = ("zeta alpha " + n).Split(' ');
        Array.Sort(words);
        words[0] += "!";
        Show(in words);
        Console.WriteLine(string.Join("-", words));
        Console.WriteLine(string.Join('/', words));
        Console.WriteLine(string.Concat(words));
        Console.WriteLine(string.Join(", ", "x y z".Split(' ')));

        Console.WriteLine($"[{"  a b\t\u00a0\u2003".Trim()}] [{"  a ".TrimStart()}] [{"  a ".TrimEnd()}] [{"   ".Trim()}] [{"xxaxx".Trim('x')}] [{"xxaxx".TrimStart('x')}] [{"xxaxx".TrimEnd('x')}] [{"xx".Trim('x')}]");
        Console.WriteLine($"[{text.PadLeft(20)}] [{text.PadRight(20)}] [{"ab".PadLeft(4, '*')}] [{"ab".PadRight(4, '*')}] [{"ab".PadLeft(0)}]");
        Console.WriteLine($"[{"hello".Remove(2)}] [{"hello".Remove(1, 3)}] [{"hello".Remove(5)}] [{"hello".Insert(0, "a")}] [{"hello".Insert(5, "b")}] [{"hello".Insert(2, "")}]");
        Console.WriteLine($"[{"banana".Replace('a', 'o')}] [{"banana".Replace("an", "AN!")}] [{"banana".Replace("na", null)}] [{"aaaaa".Replace("aa", "b")}] [{"banana".Replace("x", "y")}]");
        char[] letters = "hello".ToCharArray();
        Array.Reverse(letters);
        Console.WriteLine(new string(letters) + "hello".ToCharArray(1, 3).Length);
    }
}

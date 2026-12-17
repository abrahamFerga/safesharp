using System;

sealed class Label
{
    public string Text = "initial";
    public string Other { get; set; } = "";
}

static class Program
{
    const string Greeting = "hello" + ", " + "world";

    static string Pick(int n) => n == 0 ? "zero" : n < 0 ? "negative" : "positive";

    static int Count(string text, char wanted)
    {
        int count = 0;
        foreach (char c in text) if (c == wanted) count++;
        return count;
    }

    static bool IsPalindrome(string text)
    {
        for (int i = 0, j = text.Length - 1; i < j; i++, j--)
        {
            if (text[i] != text[j]) return false;
        }

        return true;
    }

    static int Main()
    {
        Console.WriteLine(Greeting);
        Console.WriteLine(Greeting.Length);
        Console.WriteLine($"{Pick(0)}, {Pick(-5)}, {Pick(5)}");
        Console.WriteLine($"{Count("mississippi", 's')} {IsPalindrome("level")} {IsPalindrome("levels")} {IsPalindrome("")}");
        string a = "ab", b = "abc";
        Console.WriteLine($"{a == b} {a != b} {a == "ab"} {"" == ""} {Pick(1) == "positive"}");
        Console.WriteLine("tab\tquote\"backslash\\brace{}");
        Console.WriteLine($"{{{a}}} {b[1]}{b[b.Length - 1]} {'\''}");
        Console.Write("no newline");
        Console.Write("");
        Console.WriteLine();
        Console.WriteLine("line\nbreak");
        Console.WriteLine("zero\0byte");
        var label = new Label();
        Console.WriteLine($"[{label.Text}] [{label.Other}]");
        label.Text = label.Other;
        label.Other = b;
        Console.WriteLine($"[{label.Text}] [{label.Other}] {label.Other.Length}");
        string copy = label.Other;
        label = new Label { Text = copy };
        Console.WriteLine(label.Text);
        Console.WriteLine(@"verbatim \n");
        return "four".Length;
    }
}

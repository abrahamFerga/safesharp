using System;

sealed class Named
{
    public string Text;

    public Named(int n)
    {
        Text = "none";
        if (n < 0) { return; }
        Program.Name(n, out string found);
        Text = found;
    }
}

static class Program
{
    public static void Name(int n, out string text) { text = n > 1 ? "many" + n : "one"; }

    static bool Find(int n, out string? text) { text = n > 1 ? "found" + n : null; return n > 1; }

    // The variable of the out argument exists on every way out of the method, also on those before its declaration.
    static string Early(int n)
    {
        if (n == 0) { return "zero"; }
        for (int i = 0; i < 3; i++)
        {
            if (i == n) { return "loop" + i; }
        }

        Name(n, out string text);
        if (n > 5) { return text; }
        if (Find(n, out var other) && other != null) { return text + other; }
        return "end";
    }

    static int Both(int n)
    {
        if (n > 0) { return 1; } else { return 2; }
    }

    static int Main()
    {
        for (int i = 0; i < 8; i++)
        {
            Console.WriteLine(Early(i));
        }

        Console.WriteLine(new Named(-1).Text + new Named(7).Text);
        return Both(3);
    }
}

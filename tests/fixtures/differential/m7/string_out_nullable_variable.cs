using System;

sealed class Cell { public string? Text; public string Name = "name"; }

static class Program
{
    static bool Get(int i, out string text) { text = "t" + i; return i > 0; }

    static bool Try(int i, out string? text) { text = i > 0 ? "u" + i : null; return i > 0; }

    static int Length(string s) => s.Length;

    static int Main()
    {
        string? a = null;
        Get(10, out a);
        Console.WriteLine(a.Length + Length(a));
        a = "old" + a;
        Get(200, out a);
        Console.WriteLine(a + a.Length);
        if (a.Length > 0 && Get(3, out string? b)) { Console.WriteLine(b + b.Length); }
        if (Try(4, out var c) && c != null) { Console.WriteLine(c.Length); }
        Try(-4, out c);
        Console.WriteLine($"{c == null}");
        Try(5, out a);
        Console.WriteLine(a ?? "none");
        var cell = new Cell();
        cell.Text = "before" + a;
        Get(6, out cell.Text);
        Console.WriteLine(cell.Text.Length);
        Try(0, out cell.Text);
        Get(7, out cell.Name);
        Get(8, out _);
        Try(9, out _);
        for (int i = 0; i < 3; i++) { if (Try(i - 1, out string? d) || i == 1) { Console.Write(d ?? "null"); } }
        return (cell.Text ?? cell.Name).Length;
    }
}

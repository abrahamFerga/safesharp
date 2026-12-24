using System;

static class Program
{
    static void Show(string? line)
    {
        if (line == null) { Console.WriteLine("null"); return; }
        Console.Write('"');
        foreach (char c in line)
        {
            if (c < ' ') { Console.Write($"<{(int)c}>"); } else { Console.Write(c); }
        }
        Console.WriteLine("\" " + line.Length);
    }

    static string Required() => Console.ReadLine() ?? "none";

    static int Main()
    {
        for (int i = 0; i < 9; i++) { Show(Console.ReadLine()); }
        Console.WriteLine(Console.Read());
        Show(Console.ReadLine());
        Console.WriteLine(Console.Read() + " " + Console.Read()); // Both parts of a line end.
        Show(Required() + "+" + Required());
        Console.WriteLine(Console.Read()); // The first part. The second one is an empty line.
        Show(Console.ReadLine());
        int count = 0;
        int total = 0;
        string last = "";
        for (string? line = Console.ReadLine(); line != null; line = Console.ReadLine())
        {
            count++;
            total += line.Length;
            last = line;
        }
        Show(last);
        Show(Console.ReadLine());
        Show(Required());
        Console.WriteLine(count + " " + total + " " + Console.Read());
        return count;
    }
}

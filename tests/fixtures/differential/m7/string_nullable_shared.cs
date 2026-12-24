using System;

sealed class Node
{
    public string? Name;
    public Node? Next;
    public Node(string? name) { Name = name; }
    public string? Swap(string? by) { string? old = Name; Name = by; return old; }
}

static class Program
{
    static string? Make(int i) => i % 3 == 0 ? null : "m" + i;

    static string? Choose(bool first, string? a, string? b)
    {
        if (first) { return a ?? b; }
        string? c = b ?? a;
        if (c == null) { return null; }
        foreach (char x in c) { if (x == '5') { return c + x; } if (x == '4') { break; } }
        return c;
    }

    static char At(ref string? s, int i) => s![Replace(ref s, i)];

    static int Replace(ref string? s, int i) { s = s == null ? "was null" : null; return i; }

    static int Main()
    {
        var node = new Node(Make(1));
        for (int i = 0; i < 12; i++)
        {
            string? mine = node.Swap(Make(i));
            string? both = Choose(i % 2 == 0, mine, node.Name);
            if (string.IsNullOrEmpty(both) || both.Length > 5) { Console.WriteLine("skip"); continue; }
            string? same = both;
            both = null;
            Console.WriteLine(same + (mine ?? "-") + (node.Name ?? "-") + both);
            node = new Node(same) { Next = new Node(mine ?? same) };
        }

        string? s = "ab" + node.Name;
        Console.Write(At(ref s, 1));
        Console.WriteLine($"{s == null}");
        s = s ?? s ?? "self" + 1;
        s = s;
        Console.WriteLine(s);
        return s.Length;
    }
}

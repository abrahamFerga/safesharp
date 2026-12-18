using System;

sealed class Leaf { public int Value = 5; }

sealed class Branch
{
    public Leaf? First;
    public Leaf? Second = null;
    public Leaf? Third = new Leaf();
    public int[]? Items;
    public readonly Branch? Parent;

    public Branch() { }

    public Branch(int length)
    {
        Console.WriteLine(Items == null);
        Items = new int[length];
        First = new Leaf();
        Second = First;
        First = default;
    }
}

static class Program
{
    static void Show(in Branch b)
    {
        Console.Write(b.First == null);
        Console.Write(' ');
        Console.Write(b.Second == null);
        Console.Write(' ');
        Console.Write(b.Third == null);
        Console.Write(' ');
        Console.Write(b.Items == null);
        Console.Write(' ');
        Console.WriteLine(b.Parent == null);
    }

    static int Main()
    {
        var branch = new Branch();
        Show(in branch);
        branch = new Branch(3);
        Show(in branch);
        Leaf? leaf = default;
        var other = default(Leaf);
        int[]? items = default(int[]);
        branch = new Branch { First = new Leaf { Value = 8 }, Items = null, Third = null };
        Show(in branch);
        return leaf == null && other == null && items == null && branch.First != null ? branch.First.Value : 0;
    }
}

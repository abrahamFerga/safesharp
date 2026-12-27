using System;

sealed class Node
{
    public int Value;
    public Node(int value) { Value = value; }
}

struct Item
{
    public Node? Node;
    public string? Name;
    public int Count;
    public Item(int value) { Node = new Node(value); Name = "i" + value; Count = value; }
}

struct Reader
{
    public int Next;
    public Item Kept;

    public bool TryRead(int end, out Item item)
    {
        item = new Item(Next);
        Next++;
        return Next <= end;
    }

    public bool TryTake(out Item item)
    {
        item = Kept;
        Kept = default;
        return item.Node != null;
    }
}

static class Program
{
    static bool TryNext(ref int i, out Item item)
    {
        i++;
        item = new Item(i);
        return i < 4;
    }

    static void Fill(out Item item, int value) { item = default; if (value > 0) { item = new Item(value); } }

    static int Use(Item item) => (item.Node == null ? 0 : item.Node.Value) * 10 + item.Count;

    static int Main()
    {
        // The call fills the variable again, whether the round before has moved it or not.
        int i = 0;
        while (TryNext(ref i, out var item))
        {
            if (i == 2) { continue; }
            Console.WriteLine($"{Use(item)} {i}");
        }

        var reader = new Reader();
        Item last;
        while (reader.TryRead(3, out last))
        {
            Console.WriteLine($"{last.Name} {last.Count}");
            reader.Kept = last;
        }

        Console.WriteLine($"{last.Name} {reader.Kept.Name}");
        while (reader.TryTake(out var taken)) { Console.WriteLine(Use(taken)); }

        var a = new Item(5);
        Console.WriteLine(Use(a));
        Fill(out a, 6);
        Console.WriteLine($"{a.Name} {Use(a)}");
        Fill(out a, 7);
        Fill(out a, 0);
        Console.WriteLine($"{a.Name ?? "none"} {a.Node == null} {a.Count}");
        for (int k = 0; k < 3; k++)
        {
            Fill(out var made, k);
            if (k == 1) { continue; }
            Console.WriteLine(Use(made));
        }

        return 0;
    }
}

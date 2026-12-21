using System;

sealed class Item
{
    public int Value;
    public Item? Next;
    public Item(int value) { Value = value; }
}

static class Program
{
    static int Main()
    {
        var a = new Item?[2];
        Console.Write(a.Length);
        _ = a[1]!.Next;
        return 0;
    }
}

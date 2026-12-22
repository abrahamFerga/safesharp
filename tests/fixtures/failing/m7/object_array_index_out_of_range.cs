using System;

sealed class Item
{
    public int Value;
    public Item(int value) { Value = value; }
}

static class Program
{
    static int Main()
    {
        var a = new Item?[] { new Item(1) };
        Console.Write(a.Length);
        return a[1]!.Value;
    }
}

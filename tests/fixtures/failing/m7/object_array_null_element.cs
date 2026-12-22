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
        var a = new Item?[2];
        a[0] = new Item(1);
        Console.Write(a[0]!.Value);
        Console.Write(" ");
        return a[1]!.Value;
    }
}

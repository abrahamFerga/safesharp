using System;

sealed class Item
{
    public int Value;
    public Item(int value) { Value = value; }
}

static class Program
{
    static Item? Take(ref Item? slot) { var taken = slot; slot = null; return taken; }
    static void Exchange(ref Item?[] a, int i, int j)
    {
        var t = Take(ref a[i]);
        a[i] = Take(ref a[j]);
        a[j] = t;
    }

    static int Main()
    {
        var a = new Item?[] { new Item(1), new Item(2), new Item(3) };
        Exchange(ref a, 0, 2);
        int result = a[0]!.Value * 50 + a[1]!.Value * 10 + a[2]!.Value;
        Console.WriteLine(result);
        return result % 100;
    }
}

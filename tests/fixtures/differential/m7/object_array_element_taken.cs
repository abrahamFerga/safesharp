using System;

sealed class Item
{
    public int Value;
    public Item(int value) { Value = value; }
}

static class Program
{
    static Item? Take(ref Item? slot) { var taken = slot; slot = null; return taken; }
    static int Count(in Item?[] a)
    {
        int n = 0;
        foreach (var item in a)
        {
            if (item != null)
            {
                n++;
            }
        }

        return n;
    }

    static int Main()
    {
        var a = new Item?[] { new Item(1), new Item(2), new Item(3) };
        var b = new Item?[3];
        b[2] = Take(ref a[0]);
        var c = Take(ref a[2]);
        c!.Value = 30;
        b[0] = c;
        int result = Count(in a) * 100 + b[0]!.Value + b[2]!.Value;
        Console.WriteLine(result);
        return result % 100;
    }
}

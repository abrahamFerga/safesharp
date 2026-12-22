using System;

sealed class Item
{
    public int Value;
    public Item? Next;
    public Item(int value) { Value = value; }
}

sealed class Shelf
{
    private Item?[] _items = new Item?[] { new Item(4), null };
    public Item? At(int i) => _items[i];
}

static class Program
{
    static Item? Front(ref Item?[] a) => a[0];

    static int Main()
    {
        var a = new Item?[] { new Item(1), null };
        a[0]!.Next = new Item(2);

        // A discard or an expression statement only loads the object, which stays where it is.
        _ = a[0];
        _ = a[1];
        _ = a[0]!.Next;
        Front(ref a);
        _ = Front(ref a);
        var s = new Shelf();
        s.At(1);
        _ = s.At(0);
        var x = new Item(3);
        _ = x;
        _ = x.Next;
        Console.WriteLine(a[0]!.Next!.Value + x.Value);
        return a[0]!.Value + s.At(0)!.Value;
    }
}

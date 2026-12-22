using System;

sealed class Item
{
    public int Value;
    public Item? Next;
    public Item(int value) { Value = value; }

    // A discard of a field only loads it, so this method does not change its object.
    public int Peek() { _ = Next; return 1; }
}

sealed class Shelf
{
    private Item?[] _items = new Item?[] { new Item(4), null };
    public Item? At(int i) => _items[i];
}

static class Program
{
    static int F(in Shelf s) { _ = s.At(0)!.Next; return 1; }
    static int G(in Item x) => x.Peek();

    static int Main()
    {
        var s = new Shelf();
        var x = new Item(1);
        x.Next = new Item(2);
        x.Next!.Value += x.Peek();
        Console.WriteLine(F(in s) + G(in x));

        // A discarded conditional expression only loads the value that it chooses.
        var a = new Item?[] { new Item(5), new Item(6) };
        bool c = x.Value == 1;
        _ = c ? a[0] : a[1];
        _ = c ? x : x;
        _ = !c ? x.Next : null;
        Console.WriteLine(a[0]!.Value + a[1]!.Value + x.Value);
        return x.Next!.Value;
    }
}

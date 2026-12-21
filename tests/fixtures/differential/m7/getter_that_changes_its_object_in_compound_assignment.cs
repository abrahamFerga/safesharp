using System;

sealed class Item
{
    public int Value;
    private int _reads;
    public Item(int value) { Value = value; }

    // The getter changes its object.
    public int Prop { get { _reads++; return Value; } set { Value = value; } }
    public int Reads => _reads;
}

sealed class Shelf
{
    private Item?[] _items = new Item?[] { new Item(4) };
    public Item? At(int i) => _items[i];
}

static class Program
{
    static int Renew(ref Item? slot) { slot = new Item(7); return 9; }

    static int Main()
    {
        Item? y = new Item(2);
        var x = new Item(1);
        var a = new Item?[] { new Item(3) };
        var s = new Shelf();

        // C# calls the getter, then evaluates the operand, which replaces another object, and then calls the setter.
        x.Prop += Renew(ref y);
        a[0]!.Prop += Renew(ref y);
        s.At(0)!.Prop += Renew(ref y);
        Console.WriteLine(x.Value);
        Console.WriteLine(a[0]!.Value);
        Console.WriteLine(s.At(0)!.Value);
        Console.WriteLine(y!.Value);
        return x.Reads + a[0]!.Reads + s.At(0)!.Reads;
    }
}

using System;

sealed class Item
{
    public int Value;
    public Item(int value) { Value = value; }
}

sealed class Row<T>
{
    private T?[] _items = new T?[2];
    public void Set(int index, T value) { _items[index] = value; }
}

static class Program
{
    static Item Make(int value) { Console.Write($"make {value} "); return new Item(value); }

    static int Main()
    {
        var row = new Row<Item>();
        row.Set(1, Make(1));
        row.Set(2, Make(2));
        Console.Write("end");
        return 0;
    }
}

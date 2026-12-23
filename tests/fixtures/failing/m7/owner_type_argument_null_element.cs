using System;

sealed class Item
{
    public int Value;
    public Item(int value) { Value = value; }
}

sealed class Box<T>
{
    public T Value;
    public Box(T value) { Value = value; }
    public T Look() => Value;
}

static class Program
{
    static int Main()
    {
        var box = new Box<Item?>(new Item(1));
        Console.Write($"{box.Look()!.Value} ");
        box.Value = null;
        Console.Write(box.Look()!.Value);
        return 0;
    }
}

using System;

sealed class Item
{
    public int Value;
    public Item(int value) { Value = value; }
}

sealed class Box<T>
{
    private T _value;
    public Box(T value) { _value = value; }
    public T Look() => _value;
    public void Set(T value) { _value = value; }
    public ref T Slot() => ref _value;
}

static class Program
{
    static int Main()
    {
        var box = new Box<Item>(new Item(1));
        box.Look().Value += 10;
        Console.WriteLine(box.Look().Value);
        box.Set(new Item(2));
        box.Slot().Value *= 3;
        var item = box.Look();
        Console.WriteLine(item.Value);
        box.Slot() = new Item(7);

        var maybe = new Box<Item?>(null);
        maybe.Set(new Item(20));
        var found = maybe.Look();
        if (found != null)
        {
            Console.WriteLine(found.Value);
        }

        maybe.Set(null);
        Console.WriteLine(maybe.Look() == null);
        return box.Look().Value;
    }
}

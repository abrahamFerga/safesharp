using System;

sealed class Item
{
    public int Value;
    public Item(int value) { Value = value; }
}

sealed class Cell<T>
{
    public T Value;
    public Cell(T value) { Value = value; }
}

sealed class Shelf<T>
{
    private Cell<T?> _cell = new Cell<T?>(default);

    public bool IsEmpty => _cell.Value == null;

    public void Put(T value) { _cell.Value = value; }

    public T? Look() => _cell.Value;

    public Cell<T?> Exchange(Cell<T?> other)
    {
        T? held = other.Value;
        other.Value = Take(ref _cell.Value);
        _cell.Value = held;
        return other;
    }

    private static T? Take(ref T? slot)
    {
        T? taken = slot;
        slot = default;
        return taken;
    }
}

static class Program
{
    static int Main()
    {
        var shelf = new Shelf<Item>();
        Console.WriteLine(shelf.IsEmpty);
        shelf.Put(new Item(4));
        Console.WriteLine($"{shelf.IsEmpty} {shelf.Look()!.Value}");
        Cell<Item?> cell = shelf.Exchange(new Cell<Item?>(null));
        Console.WriteLine($"{shelf.IsEmpty} {cell.Value!.Value}");

        Cell<Item> full = new Cell<Item>(new Item(8));
        Cell<Cell<Item?>> outer = new Cell<Cell<Item?>>(cell);
        outer.Value.Value = null;

        var numbers = new Shelf<int>();
        Console.WriteLine($"{numbers.IsEmpty} {numbers.Look()}");
        numbers.Put(5);
        Cell<int> number = numbers.Exchange(new Cell<int>(6));
        return full.Value.Value * 10 + number.Value + numbers.Look();
    }
}

using System;

sealed class Item
{
    public int Value;
    public Item(int value) { Value = value; }
}

struct Point
{
    public int X;
    public int Y;
}

sealed class Pile<T>
{
    private T?[] _items = new T?[1];
    private int _count;

    public int Count => _count;

    public T? this[int index] => _items[index];

    public void Push(T item)
    {
        if (_count == _items.Length)
        {
            Grow();
        }

        _items[_count] = item;
        _count++;
    }

    public T? Pop()
    {
        if (_count == 0)
        {
            return default;
        }

        _count--;
        return Take(ref _items[_count]);
    }

    private void Grow()
    {
        var larger = new T?[_items.Length * 2];
        for (int i = 0; i < _items.Length; i++)
        {
            larger[i] = Take(ref _items[i]);
        }

        _items = larger;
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
        var numbers = new Pile<int>();
        var points = new Pile<Point>();
        var items = new Pile<Item>();
        var maybe = new Pile<Item?>();
        for (int i = 1; i <= 5; i++)
        {
            numbers.Push(i);
            points.Push(new Point { X = i, Y = i * i });
            items.Push(new Item(i * 100));
            if (i % 2 == 0)
            {
                maybe.Push(null);
            }
            else
            {
                maybe.Push(new Item(i));
            }
        }

        int first = numbers[0];
        numbers.Push(first + numbers[4]);
        Console.WriteLine($"{numbers.Pop()} {numbers.Pop()} {numbers.Count}");
        var point = points[2];
        points.Pop();
        Console.WriteLine($"{point.X} {point.Y} {points[3].Y}");
        items[1]!.Value++;
        items[1]!.Value += 5;
        Console.WriteLine(items[1]!.Value);
        while (items.Count > 0)
        {
            var item = items.Pop();
            if (item != null)
            {
                Console.Write($"{item.Value} ");
            }
        }

        Console.WriteLine(items.Pop() == null);
        int missing = 0;
        for (int i = 0; i < maybe.Count; i++)
        {
            if (maybe[i] == null)
            {
                missing++;
            }
        }

        return missing * 10 + numbers.Pop();
    }
}

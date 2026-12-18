using System;

sealed class Numbers
{
    private int[]? _items;
    private int _count;

    public void Add(int value)
    {
        if (_items == null)
        {
            _items = new int[2];
        }
        else if (_count == _items.Length)
        {
            var larger = new int[_count * 2];
            for (int i = 0; i < _count; i++)
            {
                larger[i] = _items[i];
            }

            _items = larger;
        }

        _items[_count++] = value;
    }

    public int Sum()
    {
        int sum = 0;
        if (_items is not null)
        {
            foreach (int item in _items)
            {
                sum += item;
            }
        }

        return sum;
    }

    public int Capacity => _items == null ? 0 : _items.Length;

    public int[]? Detach()
    {
        var items = _items;
        _items = null;
        _count = 0;
        return items;
    }
}

static class Program
{
    static int Length(in int[]? items) => items == null ? -1 : items.Length;

    static int Main()
    {
        var numbers = new Numbers();
        Console.WriteLine(numbers.Sum());
        for (int i = 1; i <= 9; i++)
        {
            numbers.Add(i);
            Console.Write(numbers.Capacity);
            Console.Write(' ');
        }

        Console.WriteLine(numbers.Sum());
        var items = numbers.Detach();
        Console.WriteLine(Length(in items));
        items![0] += 41;
        Console.WriteLine(items[0] + items[8]);
        items = numbers.Detach();
        Console.WriteLine(Length(in items));
        return numbers.Capacity;
    }
}

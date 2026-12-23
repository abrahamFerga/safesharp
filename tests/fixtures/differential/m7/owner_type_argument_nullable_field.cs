using System;

sealed class Person
{
    public int Age;
    public Person(int age) { Age = age; }
}

sealed class Slot<T>
{
    private T? _value;
    public int Changes { get; private set; }
    public bool IsEmpty => _value == null;
    public T? Peek => _value;

    public void Put(T? value)
    {
        _value = value;
        Changes++;
    }

    public T? Take()
    {
        T? taken = _value;
        _value = default;
        Changes++;
        return taken;
    }
}

sealed class Row<T>
{
    private T?[] _items;
    public Row(int size) { _items = new T?[size]; }
    public T? this[int i] => _items[i];
    public void Put(int i, T? value) { _items[i] = value; }
    public T? Take(int i) => Move(ref _items[i]);

    private static T? Move(ref T? slot)
    {
        T? taken = slot;
        slot = default;
        return taken;
    }

    public int Used()
    {
        int n = 0;
        foreach (var item in _items)
        {
            if (item != null)
            {
                n++;
            }
        }

        return n;
    }
}

static class Program
{
    static int Main()
    {
        var slot = new Slot<Person>();
        Console.WriteLine(slot.IsEmpty);
        slot.Put(new Person(4));
        slot.Peek!.Age++;
        var taken = slot.Take();
        Console.WriteLine(taken!.Age);
        Console.WriteLine(slot.IsEmpty);
        slot.Put(taken);
        slot.Put(new Person(6));

        var maybe = new Slot<Person?>();
        maybe.Put(null);
        Console.WriteLine(maybe.IsEmpty);
        maybe.Put(slot.Take());
        Console.WriteLine(maybe.Peek!.Age);

        var number = new Slot<int>();
        number.Put(5);
        int first = number.Take();
        Console.WriteLine(first * 10 + number.Peek);

        var row = new Row<Person>(3);
        row.Put(0, new Person(1));
        row.Put(2, maybe.Take());
        int other = row[2]!.Age;
        row[0]!.Age += other;
        var moved = row.Take(0);
        row.Put(1, moved);
        Console.WriteLine(row.Used());
        Console.WriteLine(row[1]!.Age);
        var numbers = new Row<int>(3);
        numbers.Put(1, 8);
        Console.WriteLine(numbers.Used() * 10 + numbers.Take(1) + numbers[1]);
        return slot.Changes + maybe.Changes + row[1]!.Age;
    }
}

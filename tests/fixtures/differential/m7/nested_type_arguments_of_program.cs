using System;
using System.Collections.Generic;

sealed class Item
{
    public int Id { get; }
    public int Value;

    public Item(int id)
    {
        Id = id;
        Value = id * 10;
    }
}

sealed class Box<T>
{
    private T _value;

    public Box(T value)
    {
        _value = value;
    }

    public T Value => _value;

    public void Set(T value)
    {
        _value = value;
    }
}

static class Program
{
    static void Swap<T>(ref T? a, ref T? b)
    {
        T? c = a;
        a = b;
        b = c;
    }

    static T Choose<T>(bool first, T a, T b)
    {
        if (first)
        {
            return a;
        }

        return b;
    }

    static int Main()
    {
        var box = new Box<List<int>>(new List<int> { 1 });
        box.Value.Add(2);
        Console.WriteLine(box.Value.Count);
        box.Set(new List<int> { 4, 5, 6 });
        Console.WriteLine(box.Value[2]);

        var boxes = new List<Box<int[]>> { new Box<int[]>(new int[3]) };
        boxes[0].Value[1] = 8;
        Console.WriteLine(boxes[0].Value[1]);

        List<Item>? few = new List<Item> { new Item(1) };
        List<Item>? many = new List<Item> { new Item(2), new Item(3), new Item(4) };
        Swap(ref few, ref many);
        Console.WriteLine(few!.Count);
        var chosen = Choose<List<Item>?>(false, few, many);
        Console.WriteLine(chosen![0].Value);

        int[]? a = new int[] { 1, 2 };
        int[]? b = null;
        Swap(ref a, ref b);
        Console.WriteLine(a == null ? 1 : 0);
        var array = Choose(true, b!.Length, 5);
        return array * 10 + b![1];
    }
}

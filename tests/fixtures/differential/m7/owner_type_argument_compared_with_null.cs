using System;

sealed class Item
{
    public int Value;
    public Item(int value) { Value = value; }
}

static class Program
{
    static int Next(ref int calls) { calls++; return calls; }

    static string Describe<T>(T value, T? other)
    {
        if (value == null)
        {
            return other is null ? "null null" : "null value";
        }

        if (other is not null && value != null)
        {
            return "value value";
        }

        return "value null";
    }

    static int Count<T>(in T?[] values)
    {
        int count = 0;
        foreach (var value in values)
        {
            if (value is not null)
            {
                count++;
            }
        }

        return count;
    }

    static bool IsNull<T>(T value) => value is null;

    static int Main()
    {
        Console.WriteLine(Describe(1, 0));
        Console.WriteLine(Describe<Item>(new Item(1), null));
        Console.WriteLine(Describe<Item?>(null, new Item(1)));
        Console.WriteLine(Describe<Item?>(null, null));
        Console.WriteLine(Describe(new Item(1), new Item(2)));
        int calls = 0;
        Console.WriteLine($"{IsNull(Next(ref calls))} {IsNull<Item?>(null)} {IsNull(new Item(3))} {calls}");
        var numbers = new int[] { 0, 1, 2 };
        var items = new Item?[] { new Item(0), null, new Item(2) };
        return Count<int>(in numbers) * 10 + Count<Item>(in items);
    }
}

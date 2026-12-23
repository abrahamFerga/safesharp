using System;

sealed class Item
{
    public int Value;
    public Item(int value) { Value = value; }
}

struct Chooser
{
    public bool First;
    public T Choose<T>(T a, T b)
    {
        if (First)
        {
            return a;
        }

        return b;
    }
}

static class Slots<T>
{
    public static T? Take(ref T? slot)
    {
        T? taken = slot;
        slot = default;
        return taken;
    }
}

static class Program
{
    static void Swap<T>(ref T? a, ref T? b)
    {
        T? held = a;
        a = b;
        b = held;
    }

    static T Same<T>(T value) => value;

    static T Twice<T>(T value) => Same(Same<T>(value));

    static void Drop<T>(T value) { }

    static int Main()
    {
        Item? a = new Item(1);
        Item? b = null;
        Swap(ref a, ref b);
        Console.WriteLine(a == null);
        Console.WriteLine(b!.Value);
        Item? taken = Slots<Item>.Take(ref b);
        Console.WriteLine(b == null);
        Drop(Slots<Item>.Take(ref b));

        int x = 3;
        int y = 4;
        Swap<int>(ref x, ref y);
        int zero = Slots<int>.Take(ref x);
        Console.WriteLine($"{x} {y} {zero}");

        var second = new Chooser { First = false };
        var chosen = second.Choose(new Item(5), Twice(new Item(6)));
        Drop(taken);
        return chosen.Value + second.Choose(1, 2) + Twice(20);
    }
}

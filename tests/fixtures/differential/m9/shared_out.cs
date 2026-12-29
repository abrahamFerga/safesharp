using System;
using System.Collections.Generic;
using SafeSharp;

// The place of an 'out' argument can have a share already, which the call gives up.
static class Program
{
    static int Main()
    {
        var first = new Shared<Item>(new Item(1));
        var items = new Shared<Item>?[2];
        items[0] = first;
        Make(2, out items[0]);
        Make(3, out items[1]);
        Make(4, out items[1]);
        Console.WriteLine(first.Value.Number);
        Console.WriteLine(NumberOf(items[0]) + NumberOf(items[1]));

        var holder = new Holder();
        Make(5, out holder.Held);
        if (Make(6, out holder.Held) && Make(7, out holder.Inner.Held))
        {
            Console.WriteLine(NumberOf(holder.Held) + NumberOf(holder.Inner.Held));
        }

        var link = new Link { Held = first };
        Make(0, out link.Held);
        Console.WriteLine(link.Held == null);

        var byName = new Dictionary<int, Shared<Item>>();
        byName[1] = first;
        Console.WriteLine(byName.TryGetValue(1, out holder.Held));
        Console.WriteLine(holder.Held == first);
        Console.WriteLine(byName.TryGetValue(2, out holder.Held));
        Console.WriteLine(holder.Held == null);

        Shared<Item>? passed = first;
        Again(ref passed);
        Console.WriteLine(NumberOf(passed));
        Twice(out passed);
        Console.WriteLine(NumberOf(passed));
        Twice(out holder.Held);
        Twice(out holder.Held);
        Console.WriteLine(NumberOf(holder.Held));
        return 0;
    }

    static bool Make(int number, out Shared<Item>? made)
    {
        made = number > 0 ? new Shared<Item>(new Item(number)) : null;
        return number > 0;
    }

    static void Again(ref Shared<Item>? item)
    {
        Make(8, out item);
        Make(9, out item);
    }

    static void Twice(out Shared<Item>? item)
    {
        Make(10, out item);
        Make(11, out item);
    }

    static int NumberOf(Shared<Item>? item) => item == null ? 0 : item.Value.Number;
}

sealed class Item
{
    public int Number { get; }

    public Item(int number)
    {
        Number = number;
    }
}

struct Link
{
    public Shared<Item>? Held;
}

sealed class Holder
{
    public Shared<Item>? Held;
    public Link Inner;
}

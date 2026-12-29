using System;
using System.Collections.Generic;
using SafeSharp;

static class Program
{
    static int Main()
    {
        var a = Make("a", 1);
        var b = Make("b", 2);
        Console.WriteLine(Pick(a, b, true).Value.Name + Pick(a, b, false).Value.Name);
        Console.WriteLine(Early(a, 0) + Early(a, 1) + Early(a, 2));

        // The same variable on both sides, in a loop, and with parts of itself.
        var x = a;
        x = Twice(x);
        for (int i = 0; i < 5; i++)
        {
            var old = x;
            x = i % 2 == 0 ? b : old;
            if (i == 3)
            {
                continue;
            }

            Console.Write(old == x);
        }

        Console.WriteLine();
        Shared<Item>? maybe = null;
        Console.WriteLine((maybe ?? a) == a);
        maybe = b;
        Console.WriteLine((maybe ?? a) == b);
        Console.WriteLine(maybe == b && b == maybe && maybe != a);

        // In structs, unions, options and collections.
        var pair = new Pair { Left = a, Right = b };
        var copy = pair;
        pair.Left = b;
        Console.WriteLine(copy.Left == a && pair.Left == pair.Right);
        Show(new Something { Item = a });
        Show(new Nothing());
        var option = Find(3);
        Console.WriteLine(option is Some<Shared<Item>> some ? some.Value.Value.Name : "none");
        Console.WriteLine(Find(-1).IsSome);
        Console.WriteLine(Find(5).Unwrap().Value.Number);
        var queue = new Queue<Shared<Item>>();
        var stack = new Stack<Shared<Item>?>();
        for (int i = 0; i < 6; i++)
        {
            queue.Enqueue(i < 3 ? a : b);
            stack.Push(i == 2 ? null : a);
        }

        queue.Dequeue();
        if (queue.TryPeek(out var next))
        {
            Console.WriteLine(next == a);
        }

        while (stack.TryPop(out var top))
        {
            Console.Write(top == null ? "-" : top.Value.Name);
        }

        Console.WriteLine();
        Console.WriteLine(Twice(a) == a);
        Console.WriteLine(Twice(new Shared<int>(5)).Value);
        Swap(ref a, ref b);
        Console.WriteLine(a.Value.Name + b.Value.Name);
        Console.WriteLine(Name(in a) + Name(in b));

        // A loan of the content lasts longer than the variable from which the share came.
        var content = Make("temporary", 3).Value;
        Console.WriteLine(content.Name);
        var words = new Shared<List<string>>(new List<string>(new Shared<int>(2).Value) { "one", "two" });
        foreach (var word in words.Value)
        {
            Console.WriteLine(word);
        }

        var nested = new Shared<Shared<Item>>(a);
        Console.WriteLine(nested.Value == a);
        Console.WriteLine(nested.Value.Value.Number);
        var none = new Shared<string?>(null);
        Console.WriteLine(none.Value == null);
        return 0;
    }

    static Shared<Item> Make(string name, int number) => new Shared<Item>(new Item(name, number));

    static Shared<Item> Pick(Shared<Item> a, Shared<Item> b, bool first)
    {
        if (first)
        {
            return a;
        }

        a = b;
        return a;
    }

    static int Early(Shared<Item> item, int when)
    {
        var other = item;
        if (when == 0)
        {
            return 1;
        }

        Shared<Item> later;
        if (when == 1)
        {
            later = other;
            return later.Value.Number * 10;
        }

        later = Make("later", 100);
        return later.Value.Number;
    }

    static void Show(Choice choice)
    {
        switch (choice)
        {
            case Something something:
                Console.WriteLine(something.Item == null ? "no item" : something.Item.Value.Name);
                break;
            case Nothing:
                Console.WriteLine("nothing");
                break;
        }
    }

    static Option<Shared<Item>> Find(int number)
    {
        if (number < 0)
        {
            return new None();
        }

        return new Some<Shared<Item>>(Make("found", number));
    }

    static T Twice<T>(T value)
    {
        var stack = new Stack<T>();
        stack.Push(value);
        return stack.Pop();
    }

    static void Swap(ref Shared<Item> a, ref Shared<Item> b)
    {
        var old = a;
        a = b;
        b = old;
    }

    static string Name(in Shared<Item> item) => item.Value.Name;
}

sealed class Item
{
    public string Name { get; }
    public int Number { get; }

    public Item(string name, int number)
    {
        Name = name;
        Number = number;
    }
}

struct Pair
{
    public Shared<Item>? Left;
    public Shared<Item>? Right;
}

struct Something
{
    public Shared<Item>? Item;
}

struct Nothing
{
}

union Choice(Something, Nothing);

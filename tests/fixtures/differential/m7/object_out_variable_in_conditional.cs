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

sealed class Holder
{
    public Item First;
    public Item? Second;

    public Holder(Item first)
    {
        First = first;
    }
}

static class Program
{
    static bool Make(int id, out Item? made)
    {
        made = id > 0 ? new Item(id) : null;
        return id > 0;
    }

    static T Or<T>(ref Stack<T> stack, T other) => stack.TryPop(out var top) ? top : other;

    static T? OrNull<T>(ref Queue<T> queue) => !queue.TryDequeue(out T? first) ? default : first;

    static int Take(Item item) => item.Id;

    static int TakeMaybe(Item? item) => item is null ? -1 : item.Id;

    static int Main()
    {
        var stack = new Stack<Item>();
        for (int i = 1; i <= 9; i++)
        {
            stack.Push(new Item(i));
        }

        // The variable of the condition is declared after the type of the whole expression is known.
        var inferred = stack.TryPop(out var a) ? a : new Item(100);
        Item needed = stack.TryPop(out var b) ? b : new Item(100);
        Item? maybe = stack.TryPop(out Item? c) ? c : new Item(100);
        var negated = !stack.TryPop(out var d) ? new Item(100) : d;
        Console.WriteLine($"{inferred.Id} {needed.Id} {maybe.Id} {negated.Id}");

        // As an argument, in a field and as an element.
        Console.WriteLine(Take(stack.TryPop(out var e) ? e : new Item(100)));
        Console.WriteLine(TakeMaybe(stack.TryPop(out var f) ? f : new Item(100)));
        var holder = new Holder(stack.TryPop(out var g) ? g : new Item(100));
        holder.Second = stack.TryPop(out var h) ? h : null;
        holder.First = stack.TryPop(out var i1) ? i1 : new Item(100);
        Console.WriteLine($"{holder.First.Id} {holder.Second!.Id}");
        holder.First = stack.TryPop(out var j) ? j : new Item(100);
        Console.WriteLine(holder.First.Id);

        var list = new List<Item> { Make(5, out var k) && k is not null ? k : new Item(100), Make(0, out var l) && l is not null ? l : new Item(101) };
        list.Add(Make(0, out var m) ? new Item(7) : Make(6, out var n) && n is not null ? n : new Item(102));
        foreach (var item in list)
        {
            Console.WriteLine(item.Id);
        }

        // One generic method for objects, values, lists and arrays.
        var numbers = new Stack<int>();
        numbers.Push(4);
        Console.WriteLine($"{Or(ref numbers, 8)} {Or(ref numbers, 8)}");
        stack.Push(new Item(11));
        Console.WriteLine($"{Or(ref stack, new Item(12)).Id} {Or(ref stack, new Item(12)).Id}");
        var rows = new Stack<List<int>>();
        rows.Push(new List<int> { 1, 2, 3 });
        Console.WriteLine($"{Or(ref rows, new List<int>()).Count} {Or(ref rows, new List<int>()).Count}");
        var arrays = new Queue<int[]>();
        arrays.Enqueue(new int[6]);
        Console.WriteLine($"{OrNull(ref arrays)!.Length} {OrNull(ref arrays) is null}");
        return needed.Value % 100;
    }
}

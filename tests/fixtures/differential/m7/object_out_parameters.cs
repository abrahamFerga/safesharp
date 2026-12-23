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

sealed class Pool
{
    private Stack<Item> _free = new Stack<Item>();
    private Item? _last;

    public bool TryTake(int id, out Item? item)
    {
        if (id < 0)
        {
            item = null;
            return false;
        }

        if (_free.TryPop(out var free))
        {
            free.Value = -id;
            item = free;
            return true;
        }

        item = new Item(id);
        item.Value++;
        return true;
    }

    public void Return(Item item) => _free.Push(item);

    public void Exchange(Item item, out Item? old)
    {
        old = _last;
        _last = item;
    }
}

static class Program
{
    static bool TryLast<T>(ref Stack<T> from, out T? last, out int count)
    {
        last = default;
        count = 0;
        while (from.TryPop(out var item))
        {
            last = item;
            count++;
        }

        return count > 0;
    }

    static int Main()
    {
        var pool = new Pool();
        Item? item;
        Console.WriteLine(pool.TryTake(-1, out item));
        Console.WriteLine(item == null);
        pool.TryTake(3, out item);
        Console.WriteLine(item!.Value);
        pool.Return(item);
        pool.TryTake(4, out item);
        Console.WriteLine(item!.Id);
        Console.WriteLine(item!.Value);
        pool.Exchange(item, out var old);
        Console.WriteLine(old == null);
        pool.Exchange(new Item(5), out old);
        Console.WriteLine(old!.Id);
        pool.Exchange(new Item(6), out _);
        pool.Exchange(new Item(7), out old);
        Console.WriteLine(old!.Id);

        var items = new Stack<Item>();
        items.Push(old);
        items.Push(new Item(8));
        Console.WriteLine(TryLast(ref items, out var last, out int count));
        Console.WriteLine(last == null ? 0 : last.Id);
        var numbers = new Stack<int>();
        numbers.Push(9);
        TryLast(ref numbers, out int number, out int more);
        Console.WriteLine(number);
        return count + more;
    }
}

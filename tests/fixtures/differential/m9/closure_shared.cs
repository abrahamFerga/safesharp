using System;
using System.Collections.Generic;
using SafeSharp;

// A lambda borrows a share, a lock or a channel as every other variable, also on a started thread and for a method of the library.
sealed class Item
{
    public string Name = "";
    public int Rank;
}

sealed class Total
{
    public long Sum;
    public Shared<Item>? Best;
}

sealed class Adding : IChange<Total>
{
    private readonly Shared<Item> _item;

    public Adding(Shared<Item> item)
    {
        _item = item;
    }

    public void Change(ref Total content)
    {
        content.Sum += _item.Value.Rank;
        if (content.Best == null || content.Best.Value.Rank < _item.Value.Rank)
        {
            content.Best = _item;
        }
    }
}

sealed class Showing : IChange<Total>
{
    public void Change(ref Total content)
    {
        Console.WriteLine($"{content.Sum} {(content.Best == null ? "none" : content.Best.Value.Name)}");
    }
}

sealed class Work : IJob
{
    private readonly Shared<Locked<Total>> _total;
    private readonly Shared<Channel<Shared<Item>>> _items;
    private readonly Shared<Item> _limit;
    private readonly List<Shared<Item>> _all = new List<Shared<Item>>();

    public Work(Shared<Locked<Total>> total, Shared<Channel<Shared<Item>>> items, Shared<Item> limit)
    {
        _total = total;
        _items = items;
        _limit = limit;
    }

    public void Run()
    {
        while (_items.Value.Receive(out var item))
        {
            _all.Add(item);
        }

        // The lambda captures a share that a field of the job has, and one of the thread.
        int removed = _all.RemoveAll(i => i.Value.Rank > _limit.Value.Rank);
        var limit = _limit;
        _all.Sort((a, b) => Distance(in a, in limit) - Distance(in b, in limit));
        string names = $"{removed}:";
        Shared<Item>? last = null;
        Each(in _all, i =>
        {
            names += " " + i.Value.Name;
            last = i;
        });
        Console.WriteLine(names);
        Console.WriteLine(last == null ? "none" : last.Value.Name);
        var total = _total;
        Each(in _all, i =>
        {
            var adding = new Adding(i);
            total.Value.Change(ref adding);
        });
        int found = _all.FindIndex(i => i == limit);
        Console.WriteLine(found);
        Console.WriteLine(_all.Exists(i => i.Value.Name == "c") && !_all.TrueForAll(i => i.Value.Rank > 3));
    }

    private static int Distance(in Shared<Item> a, in Shared<Item> b) => Math.Abs(a.Value.Rank - b.Value.Rank);

    private static void Each(in List<Shared<Item>> items, Action<Shared<Item>> action)
    {
        foreach (var item in items)
        {
            action(item);
        }
    }
}

static class Program
{
    static Shared<Item> Make(Func<int, string> name, int rank) => new Shared<Item>(new Item { Name = name(rank), Rank = rank });

    static int Main()
    {
        var total = new Shared<Locked<Total>>(new Locked<Total>(new Total()));
        var items = new Shared<Channel<Shared<Item>>>(new Channel<Shared<Item>>(3));
        string letters = "abcdefghij";
        var limit = Make(i => letters.Substring(i, 1), 7);
        using (var worker = Threads.Start(new Work(total, items, limit)))
        {
            Action<int> send = i => items.Value.Send(Make(n => letters.Substring(n, 1), i));
            for (int i = 0; i < 10; i++)
            {
                send(i);
            }

            items.Value.Send(limit);
            items.Value.Complete();
        }

        var showing = new Showing();
        total.Value.Change(ref showing);

        // The lambda can put another object into the variable that it captures, and the old share is given back.
        Shared<Item>? current = limit;
        Action<bool> next = isKept => current = isKept ? Make(n => $"new {n}", 5) : null;
        next(true);
        next(false);
        next(true);
        Console.WriteLine(current == null ? "none" : current.Value.Name);
        Action clear = () => current = null;
        clear();
        Console.WriteLine(current == null);
        return 0;
    }
}

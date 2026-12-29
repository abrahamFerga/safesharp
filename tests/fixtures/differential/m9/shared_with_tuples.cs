using System;
using System.Collections.Generic;
using SafeSharp;

// Shares, locks, channels and jobs together with tuples, nullable values, record structs, 'with', deconstruction and own keys.
sealed class Item
{
    public string Name = "";
    public int Rank;
    public (int From, Shared<Item>? To) Link;
}

record struct Entry(Shared<Item>? Item, int? Count);

readonly record struct Name(string? First, int Number);

readonly struct Key : IEquatable<Key>, IComparable<Key>
{
    public readonly Shared<Item>? Item;
    public readonly int? Extra;

    public Key(Shared<Item>? item, int? extra)
    {
        Item = item;
        Extra = extra;
    }

    public bool Equals(Key other) => Item == other.Item && Extra == other.Extra;

    public override bool Equals(object? other) => other is Key key && Equals(key);

    public override int GetHashCode() => (Item == null ? 0 : Item.Value.Rank) + (Extra ?? -1);

    public int CompareTo(Key other)
    {
        var (mine, others) = (Rank(), other.Rank());
        return mine.CompareTo(others);
    }

    private (int, int) Rank() => (Item == null ? -1 : Item.Value.Rank, Extra ?? -1);
}

struct Add : IChange<(int Sum, Shared<Item>? Last)>
{
    public Shared<Item>? Item;
    public (int Sum, Shared<Item>? Last) Before;

    public void Change(ref (int Sum, Shared<Item>? Last) content)
    {
        Before = content;
        content.Sum += Item == null ? 0 : Item.Value.Rank;
        content.Last = Item;
    }
}

sealed class Job : IJob
{
    private readonly (Shared<Channel<(int, Shared<Item>?)>>? In, Shared<Channel<Entry>>? Out) _ends;
    private readonly int? _limit;

    public Job(Shared<Channel<(int, Shared<Item>?)>> input, Shared<Channel<Entry>> output, int? limit)
    {
        _ends = (input, output);
        _limit = limit;
    }

    public void Run()
    {
        var (input, output) = _ends;
        if (input == null || output == null)
        {
            return;
        }

        while (input.Value.Receive(out var pair))
        {
            var (number, item) = pair;
            output.Value.Send(new Entry(item, number > (_limit ?? 3) ? null : number));
        }

        output.Value.Complete();
    }
}

static class Program
{
    static Shared<Item> Of(string name, int rank) => new Shared<Item>(new Item { Name = name, Rank = rank });

    static (Shared<Item> First, Shared<Item> Second) Both(Shared<Item> a, Shared<Item> b) => (b, a);

    static string Show(Shared<Item>? item) => item == null ? "none" : item.Value.Name;

    static (Shared<Item>?, int)? Maybe(int i) => i % 2 == 0 ? (Of($"even {i}", i), i) : null;

    static int Main()
    {
        // Tuples and deconstruction.
        var (a, b) = (Of("a", 1), Of("b", 2));
        (a, b) = (b, a);
        Console.WriteLine($"{a.Value.Name}{b.Value.Name}");
        var both = Both(a, b);
        Console.WriteLine($"{both.First == b} {both.Second == a}");
        (b, var c) = both;
        Console.WriteLine($"{b.Value.Name}{c.Value.Name}");
        both.First = both.Second;
        Console.WriteLine(both.First == both.Second);
        (Shared<Item>? x, (int, Shared<Item>?) nested) = (null, (5, a));
        (x, nested.Item2) = (nested.Item2, x);
        Console.WriteLine($"{Show(x)} {Show(nested.Item2)}");
        var array = new Shared<Item>?[] { a, b, null };
        (array[0], array[2]) = (array[2], array[0]);
        (_, array[1]) = both;
        Console.WriteLine($"{Show(array[0])} {Show(array[1])} {Show(array[2])}");

        // Nullable values with a share in them.
        for (int i = 0; i < 3; i++)
        {
            var maybe = Maybe(i);
            if (maybe is { } there)
            {
                Console.WriteLine($"{Show(there.Item1)} {there.Item2} {maybe.Value.Item1 == there.Item1}");
            }
            else
            {
                Console.WriteLine($"{maybe == null} {Show((maybe ?? (a, 9)).Item1)}");
            }
        }

        Entry? entry = null;
        entry ??= new Entry(a, 1);
        Console.WriteLine($"{entry.HasValue} {Show(entry.Value.Item)} {Show(entry.GetValueOrDefault().Item)}");
        entry = null;

        // Record structs and 'with'.
        var first = new Entry(a, null);
        var second = first with { Count = 4 };
        second = second with { Item = b };
        var (item, count) = second;
        Console.WriteLine($"{Show(first.Item)} {Show(item)} {count ?? 0} {first.Count == null}");
        var names = new Shared<Dictionary<Name, Shared<Item>>>(new Dictionary<Name, Shared<Item>> { { new Name("n", 1), a }, { new Name(null, 1), b } });
        Console.WriteLine($"{names.Value[new Name(null, 1)] == b} {names.Value.ContainsKey(new Name("n", 2))} {new Name("a", 1) == new Name("a", 1)}");

        // Collections with own keys, tuples and shares.
        var ranks = new SortedDictionary<Key, (Shared<Item>?, int?)>();
        var seen = new HashSet<Key>();
        foreach (var each in new List<Shared<Item>> { b, a, Of("z", 0), a })
        {
            ranks[new Key(each, null)] = (each, each.Value.Rank);
            Console.Write($"{seen.Add(new Key(each, null))} ");
        }

        ranks[new Key(a, 7)] = (null, null);
        foreach (var (key, (share, rank)) in ranks)
        {
            Console.Write($"{Show(key.Item)}:{Show(share)}:{rank ?? -5} ");
        }

        Console.WriteLine();
        var list = new List<(int, Shared<Item>)> { (3, a), (1, b), (2, a) };
        list.Sort((p, q) => p.Item1 - q.Item1);
        foreach (var (number, share) in list)
        {
            Console.Write($"{number}{share.Value.Name} ");
        }

        Console.WriteLine(list.FindIndex(p => p.Item2 == a));
        (list[0], list[2]) = (list[2], list[0]);
        Console.WriteLine($"{list[0].Item1} {list[2].Item2.Value.Name}");

        // A lock around a tuple, and a share of a tuple.
        var locked = new Shared<Locked<(int Sum, Shared<Item>? Last)>>(new Locked<(int Sum, Shared<Item>? Last)>((0, null)));
        foreach (var each in array)
        {
            var add = new Add { Item = each };
            locked.Value.Change(ref add);
            Console.Write($"{add.Before.Sum}{Show(add.Before.Last)} ");
        }

        Console.WriteLine();
        var pairs = new Shared<(string, int)>(("text", 3));
        var optional = new Shared<int?>(null);
        Console.WriteLine($"{pairs.Value.Item1} {pairs.Value.Item2} {optional.Value == null} {pairs.Value == ("text", 3)}");

        // A job with tuples, and a chain through tuples.
        var input = new Shared<Channel<(int, Shared<Item>?)>>(new Channel<(int, Shared<Item>?)>(2));
        var output = new Shared<Channel<Entry>>(new Channel<Entry>(1));
        using (var worker = Threads.Start(new Job(input, output, null)))
        {
            for (int i = 2; i < 6; i++)
            {
                input.Value.Send((i, i % 2 == 0 ? a : null));
                if (output.Value.Receive(out var result))
                {
                    var (what, howMany) = result;
                    Console.Write($"{Show(what)}{howMany ?? 0} ");
                }
            }

            input.Value.Complete();
        }

        Console.WriteLine();
        var chain = a;
        for (int i = 0; i < 300; i++)
        {
            chain = new Shared<Item>(new Item { Name = $"{i}", Link = (i, chain) });
        }

        Console.WriteLine(chain.Value.Link.To!.Value.Link.From);
        return 0;
    }
}

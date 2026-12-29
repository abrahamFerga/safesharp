using System;
using System.Collections.Generic;
using SafeSharp;

// What the library lends, copies and gives away when the elements are shares, with lambdas that look at them.
sealed class Item
{
    public string Name = "";
    public int Rank;
    public Shared<Item>? Next;
}

static class Program
{
    static Shared<Item> Of(string name, int rank, Shared<Item>? next) => new Shared<Item>(new Item { Name = name, Rank = rank, Next = next });

    static string Show(in Shared<Item>? item) => item == null ? "none" : $"{item.Value.Name}{item.Value.Rank}";

    static T Twice<T>(T value, Func<T, T> change) => change(change(value));

    static int Main()
    {
        var first = Of("a", 5, null);
        var list = new List<Shared<Item>> { first, Of("b", 3, first), Of("c", 9, first), first };
        var found = list.Find(i => i.Value.Rank > 8);
        Console.WriteLine(Show(in found));
        var missing = list.Find(i => i.Value.Rank > 10);
        Console.WriteLine(missing == null);
        list.ForEach(i => Console.Write($"{i.Value.Name}{(i.Value.Next == first ? "*" : "")} "));
        Console.WriteLine(list.FindLastIndex(i => i == first));
        int count = 0;
        list.Sort((a, b) =>
        {
            count++;
            return a == b ? 0 : b.Value.Rank - a.Value.Rank;
        });
        Console.WriteLine($"{count > 0} {list[0].Value.Name} {list[list.Count - 1].Value.Name}");
        Console.WriteLine(list.RemoveAll(i => i == first));
        Console.WriteLine(found == list[0]);

        var last = Twice(first, i => Of(i.Value.Name + "'", i.Value.Rank + 1, i));
        Console.WriteLine($"{Show(in last)} {last.Value.Next!.Value.Next == first}");

        var byRank = new SortedDictionary<int, Shared<Item>>();
        foreach (var item in list)
        {
            byRank.Add(item.Value.Rank, item);
        }

        byRank[4] = first;
        byRank[4] = last;
        foreach (KeyValuePair<int, Shared<Item>> pair in byRank)
        {
            Console.Write($"{pair.Key}={pair.Value.Value.Name} ");
        }

        Console.WriteLine(byRank.ContainsKey(5));
        var queue = new PriorityQueue<Shared<Item>?, string>();
        queue.Enqueue(first, "b");
        queue.Enqueue(null, "a");
        queue.Enqueue(last, "c");
        while (queue.Count > 0)
        {
            var next = queue.Dequeue();
            Console.Write($"{Show(in next)} ");
        }

        Console.WriteLine();
        return 0;
    }
}

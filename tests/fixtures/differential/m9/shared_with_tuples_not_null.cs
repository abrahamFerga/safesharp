using System;
using System.Collections.Generic;
using System.Linq;
using SafeSharp;

// Nullable workers, jobs that are record structs or structs, lambdas and collections of tuples with shares that cannot be null.
sealed class Node
{
    public int Number;
    public (Shared<string>? Text, int Length) Info;
}

readonly record struct Send(Shared<Channel<(string?, int?)>>? To, int Count) : IJob
{
    public void Run()
    {
        if (To == null)
        {
            return;
        }

        for (int i = 0; i < Count; i++)
        {
            To.Value.Send(($"{Count}.{i}", i % 2 == 0 ? i : null));
        }

        To.Value.Complete();
    }
}

struct Add : IChange<(int, int?)>
{
    public int By;

    public void Change(ref (int, int?) content)
    {
        var (sum, last) = content;
        content = (sum + By, last == null ? By : last + 1);
    }
}

struct Read : IChange<(int, int?)>
{
    public (int, int?) Seen;

    public void Change(ref (int, int?) content) => Seen = content;
}

sealed class Adder : IJob
{
    private readonly (Shared<Locked<(int, int?)>>, string) _target;

    public Adder((Shared<Locked<(int, int?)>>, string) target)
    {
        _target = target;
    }

    public void Run()
    {
        var (locked, _) = _target;
        for (int i = 0; i < 500; i++)
        {
            var add = new Add { By = 2 };
            locked.Value.Change(ref add);
        }
    }
}

struct Holder
{
    public (Shared<Node>?, string?) Pair;
    public (Shared<Node>, string)? Other;

    public Holder((Shared<Node>?, string?) pair)
    {
        Pair = pair;
        Other = null;
    }
}

static class Program
{
    static void Receive(int count, bool isStarted)
    {
        var channel = new Shared<Channel<(string?, int?)>>(new Channel<(string?, int?)>(2));
        using Worker? worker = isStarted ? Threads.Start(new Send(channel, count)) : null;
        if (worker == null)
        {
            channel.Value.Complete();
        }

        while (channel.Value.Receive(out var item))
        {
            var (text, number) = item;
            Console.Write($"{text}:{number ?? -1} ");
        }

        Console.WriteLine(worker == null);
    }

    static (Shared<Node>, string) Make(int number, string text) => (new Shared<Node>(new Node { Number = number, Info = (new Shared<string>(text), text.Length) }), text);

    static int Main()
    {
        Receive(3, true);
        Receive(3, false);
        int jobs = 1;
        var locked = new Shared<Locked<(int, int?)>>(new Locked<(int, int?)>((0, null)));
        using (var first = Threads.Start(new Adder((locked, "a"))))
        using (Worker? second = jobs == 0 ? null : Threads.Start(new Adder((locked, "b"))))
        {
            Console.WriteLine(second != null);
        }

        var read = new Read();
        locked.Value.Change(ref read);
        Console.WriteLine($"{read.Seen.Item1} {read.Seen.Item2 ?? -1}");

        // Lambdas that capture shares and tuples.
        var one = Make(1, "one");
        var two = Make(2, "two");
        var list = new List<(Shared<Node>, string)> { two, one, two };
        var shared = one.Item1;
        Console.WriteLine($"{list.FindIndex(p => p.Item1 == shared)} {list.Exists(p => p.Item2 == two.Item2)} {list.RemoveAll(p => p.Item1 == two.Item1)} {list.Count}");
        list.Add(two);
        list.Sort((a, b) => b.Item1.Value.Number - a.Item1.Value.Number);
        foreach (var (node, text) in list)
        {
            Console.Write($"{node.Value.Number}{text}{node.Value.Info.Text!.Value}{node.Value.Info.Length} ");
        }

        Console.WriteLine();
        var array = new[] { one, two };
        (array[0], array[1]) = (array[1], array[0]);
        array[0].Item2 = "changed";
        Console.WriteLine($"{array[0].Item2} {two.Item2} {array[1].Item1.Value.Number}");
        var stack = new Stack<(Shared<Node>, string)>();
        stack.Push(one);
        stack.Push(two);
        var (top, _) = stack.Pop();
        Console.WriteLine($"{top.Value.Number} {stack.Peek().Item2}");
        var map = new Dictionary<(string, int), (Shared<Node>, string)> { { ("a", 1), one }, { ("a", 2), two } };
        map[("a", 1)] = map[("a", 2)];
        Console.WriteLine($"{map[("a", 1)].Item1 == two.Item1} {map.ContainsKey(("b", 1))}");
        var holder = new Holder((one.Item1, one.Item2));
        var copy = holder with { Other = two };
        Console.WriteLine($"{holder.Other == null} {copy.Other != null} {copy.Pair.Item1 == holder.Pair.Item1} {copy.Other!.Value.Item1.Value.Number}");
        var tuples = new Shared<List<(Shared<Node>, string)>>(list);
        var nested = new Shared<(Shared<Node>, string)>(one);
        Console.WriteLine($"{tuples.Value.Count} {nested.Value.Item2} {nested.Value.Item1.Value.Number}");
        return 0;
    }
}

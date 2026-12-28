using System;
using System.Collections.Generic;
using System.Diagnostics.Contracts;

// Parameters of a primary constructor that a class keeps: they are parts of the object like fields.
interface INamed
{
    [Pure]
    string Name();
}

sealed class Leaf(string name) : INamed
{
    public string Name() => name;
}

sealed class Tree(string name, Leaf leaf, Tree? next, List<Leaf> leaves, int[] counts) : INamed
{
    private readonly List<Tree> _children = [];
    private int _reads = 0;

    public int Depth { get; set; } = 1;

    public string Name() => name + leaf.Name() + counts[0];

    public Tree? Next() => next;

    public Tree? TakeNext()
    {
        var taken = next;
        next = null;
        return taken;
    }

    public void SetNext(Tree tree) => next = tree;

    public void Add(Leaf added)
    {
        leaves.Add(added);
        counts[^1]++;
        _children.Add(new Tree("child", new Leaf("leaf"), null, [], [1]));
        name += "'";
    }

    public Leaf First() => leaves[0];

    public int Count() => leaves.Count + _children.Count + counts[^1] + Depth + ++_reads;

}

sealed class Pair<TFirst, TSecond>(TFirst first, TSecond second)
{
    public TFirst First => first;

    public void Set(TSecond value) => second = value;

    public TSecond Second() => second;
}

sealed class Unused(int number, string text)
{
    public int Zero() => 0;

    public string Both() => text;
}

static class Program
{
    static string NameOf<T>(in T named)
        where T : INamed => named.Name();

    static void Main()
    {
        var tree = new Tree("root", new Leaf("a"), new Tree("next", new Leaf("b"), null, [], [5]), [], [0, 0]);
        Console.WriteLine(tree.Name());
        tree.Add(new Leaf("c"));
        tree.Add(new Leaf("d"));
        Console.WriteLine(tree.Name() + tree.Count() + tree.First().Name());
        Console.WriteLine(NameOf(in tree));
        Console.WriteLine(tree.Next()?.Name() ?? "none");
        var next = tree.TakeNext();
        Console.WriteLine(tree.Next() == null);
        Console.WriteLine(next!.Name());
        tree.SetNext(next);
        Console.WriteLine(tree.Next()!.Count());
        var pair = new Pair<string, Leaf>("p", new Leaf("q"));
        pair.Set(new Leaf("r"));
        Console.WriteLine(pair.First + pair.Second().Name());
        var values = new Pair<int, long>(1, 2);
        values.Set(9);
        Console.WriteLine(values.First + values.Second());
        Console.WriteLine(new Unused(1, "both").Both() + new Unused(2, "").Zero());
    }
}

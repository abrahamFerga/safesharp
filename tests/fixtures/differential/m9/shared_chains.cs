using System;
using System.Collections.Generic;
using SafeSharp;

static class Program
{
    const int Length = 20000;

    static int Main()
    {
        // Two lists with the same tail, given up in both orders.
        var tail = Build(null, Length);
        var first = Build(tail, 3);
        var second = Build(tail, Length);
        tail = null;
        Console.WriteLine(Count(first));
        first = null;
        Console.WriteLine(Count(second));
        second = null;

        // Every level has the next one three times, so there are more ways than objects.
        var tree = new Shared<Tree>(new Tree(1, new Shared<Tree>?[0]));
        for (int i = 0; i < 40; i++)
        {
            tree = new Shared<Tree>(new Tree(i, new Shared<Tree>?[] { tree, null, tree, tree }));
        }

        Console.WriteLine(tree.Value.Number);
        Console.WriteLine(tree.Value.Children[0] == tree.Value.Children[2]);

        // Through a struct, a collection, and a class that is not shared itself.
        var mixed = new Shared<Mixed>(new Mixed());
        for (int i = 0; i < Length; i++)
        {
            var next = new Mixed();
            if (i % 3 == 0)
            {
                next.Link = new Link { Target = mixed, Number = i };
            }
            else if (i % 3 == 1)
            {
                next.Others.Add(mixed);
                next.Others.Add(mixed);
            }
            else
            {
                next.Holder = new Holder(mixed);
            }

            mixed = new Shared<Mixed>(next);
        }

        Console.WriteLine(mixed.Value.Holder != null);
        return 0;
    }

    static Shared<Node>? Build(Shared<Node>? tail, int length)
    {
        for (int i = 0; i < length; i++)
        {
            tail = new Shared<Node>(new Node(i, tail));
        }

        return tail;
    }

    static int Count(Shared<Node>? list)
    {
        int count = 0;
        while (list != null)
        {
            count++;
            list = list.Value.Next;
        }

        return count;
    }
}

sealed class Node
{
    public int Number { get; }
    public Shared<Node>? Next { get; }

    public Node(int number, Shared<Node>? next)
    {
        Number = number;
        Next = next;
    }
}

sealed class Tree
{
    public int Number;
    public Shared<Tree>?[] Children;

    public Tree(int number, Shared<Tree>?[] children)
    {
        Number = number;
        Children = children;
    }
}

struct Link
{
    public Shared<Mixed>? Target;
    public int Number;
}

sealed class Holder
{
    public Shared<Mixed> Held;

    public Holder(Shared<Mixed> held)
    {
        Held = held;
    }
}

sealed class Mixed
{
    public Link Link;
    public List<Shared<Mixed>> Others = new List<Shared<Mixed>>();
    public Holder? Holder;
}

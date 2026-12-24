using System;
using System.Collections.Generic;
using SafeSharp;

// A binary tree whose nodes are found through locks, so that a recursive class contains its own lock.
internal sealed class Node
{
    private readonly int _key;

    public Node(int key)
    {
        _key = key;
    }

    public Locked<Node?> Left { get; } = new(null);

    public Locked<Node?> Right { get; } = new(null);

    public bool IsLeft(int key) => key < _key;

    public int Key => _key;
}

// A struct, because the shape of the tree, and so the number of these, depends on the order of the threads.
internal struct Insert : IChange<Node?>
{
    private readonly int _key;

    public Insert(int key)
    {
        _key = key;
    }

    public void Change(ref Node? value)
    {
        if (value == null)
        {
            value = new Node(_key);
            return;
        }

        var next = new Insert(_key);
        if (value.IsLeft(_key))
        {
            value.Left.Change(ref next);
        }
        else
        {
            value.Right.Change(ref next);
        }
    }
}

internal struct Collect : IChange<Node?>
{
    public int Count;
    public long Hash;

    public void Change(ref Node? value)
    {
        if (value != null)
        {
            var left = new Collect { Hash = Hash };
            value.Left.Change(ref left);
            var right = new Collect { Hash = left.Hash * 31 + value.Key };
            value.Right.Change(ref right);
            Count = left.Count + 1 + right.Count;
            Hash = right.Hash;
        }
    }
}

internal struct Grow : IWork<Locked<Node?>>
{
    public void Run(int thread, in Locked<Node?> shared)
    {
        for (int i = 0; i < 125; i++)
        {
            var insert = new Insert((i * 4 + thread) * 7919 % 500);
            shared.Change(ref insert);
        }
    }
}

// Values, strings, arrays and collections as what is shared.
internal struct Swap<T> : IChange<T>
    where T : unmanaged
{
    public T Last;

    public void Change(ref T value)
    {
        var old = value;
        value = Last;
        Last = old;
    }
}

internal struct AddTo : IChange<long>
{
    public long Amount;

    public void Change(ref long value)
    {
        value += Amount;
        Amount = value;
    }
}

internal sealed class Reader : IWork<List<string>>
{
    private readonly Locked<long> _length = new(0);

    public void Run(int thread, in List<string> shared)
    {
        long length = 0;
        for (int round = 0; round < 50; round++)
        {
            for (int i = thread; i < shared.Count; i += 2)
            {
                string text = shared[i];
                string both = text + thread.ToString();
                length += both.Length;
                if (both != text)
                {
                    both = text;
                }
            }
        }

        var add = new AddTo { Amount = length };
        _length.Change(ref add);
    }

    public long Total()
    {
        var add = new AddTo();
        _length.Change(ref add);
        return add.Amount;
    }
}

// Threads that start threads, with a part of an object, and with the content of a lock while it is locked.
internal struct Inner : IWork<int[]>
{
    private readonly int _factor;

    public Inner(int factor)
    {
        _factor = factor;
    }

    public void Run(int thread, in int[] shared)
    {
        int sum = 0;
        foreach (int number in shared)
        {
            sum += number * _factor;
        }

        if (sum != 6 * _factor)
        {
            Console.WriteLine("wrong");
        }
    }
}

internal sealed class Numbers : IChange<int[]>
{
    public int Sum;

    public void Change(ref int[] value)
    {
        var inner = new Inner(3);
        Threads.Run(3, in inner, in value);
        value = new int[] { value[2], value[0], value[1] };
        Sum = value[0] * 100 + value[1] * 10 + value[2];
    }
}

internal struct Outer : IWork<Locked<int[]>>
{
    public void Run(int thread, in Locked<int[]> shared)
    {
        var numbers = new Numbers();
        for (int i = 0; i < 9; i++)
        {
            shared.Change(ref numbers);
        }
    }
}

internal struct Never : IWork<string>
{
    public void Run(int thread, in string shared)
    {
        Console.WriteLine($"never {thread} {shared}");
    }
}

internal static class Program
{
    private static int Main()
    {
        var root = new Locked<Node?>(null);
        var grow = new Grow();
        Threads.Run(4, in grow, in root);
        var collect = new Collect();
        root.Change(ref collect);
        Console.WriteLine($"{collect.Count} {collect.Hash}");

        var texts = new List<string>();
        for (int i = 0; i < 20; i++)
        {
            texts.Add(new string('a', i));
        }

        var reader = new Reader();
        Threads.Run(2, in reader, in texts);
        Console.WriteLine(reader.Total());

        var numbers = new Locked<int[]>(new int[] { 1, 2, 3 });
        var outer = new Outer();
        Threads.Run(5, in outer, in numbers);
        var last = new Numbers();
        numbers.Change(ref last);
        Console.WriteLine(last.Sum);

        var never = new Never();
        string text = "text";
        Threads.Run(0, in never, in text);

        var real = new Locked<double>(1.5);
        var swap = new Swap<double> { Last = 2.5 };
        real.Change(ref swap);
        real.Change(ref swap);
        Console.WriteLine(swap.Last == 2.5);
        return texts.Count;
    }
}

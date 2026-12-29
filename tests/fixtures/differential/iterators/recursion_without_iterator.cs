using System;
using System.Collections.Generic;

// An iterator cannot go through itself, or keep a reference to an object while it waits. These are the ways that the messages recommend.
internal sealed class Tree
{
    private Tree? _left;
    private Tree? _right;
    private readonly int _value;

    public Tree(int value)
    {
        _value = value;
    }

    public void Add(int value)
    {
        if (value < _value)
        {
            if (_left is null)
            {
                _left = new Tree(value);
            }
            else
            {
                _left.Add(value);
            }
        }
        else if (_right is null)
        {
            _right = new Tree(value);
        }
        else
        {
            _right.Add(value);
        }
    }

    public IEnumerable<int> Values()
    {
        var found = new List<int>();
        Fill(ref found);
        foreach (int value in found)
        {
            yield return value;
        }
    }

    private void Fill(ref List<int> found)
    {
        if (_left != null)
        {
            _left.Fill(ref found);
        }

        found.Add(_value);
        if (_right != null)
        {
            _right.Fill(ref found);
        }
    }

    public void ForEach(Action<int> visit)
    {
        if (_left != null)
        {
            _left.ForEach(visit);
        }

        visit(_value);
        if (_right != null)
        {
            _right.ForEach(visit);
        }
    }
}

internal sealed class Node
{
    public int Value;
    public Node? Next;
}

internal sealed class Chain
{
    private readonly Node? _first = new Node { Value = 1, Next = new Node { Value = 2 } };
    private int _sum;

    public IEnumerable<int> Values()
    {
        var found = new List<int>();
        Fill(ref found);
        foreach (int value in found)
        {
            yield return value;
        }
    }

    private void Fill(ref List<int> found)
    {
        ref readonly Node? node = ref _first;
        while (node != null)
        {
            found.Add(node.Value);
            node = ref node.Next;
        }
    }

    // The loop borrows the whole object, so the field gets the sum after it.
    public int Add()
    {
        int sum = 0;
        foreach (int value in Values())
        {
            sum += value;
        }

        _sum += sum;
        return _sum;
    }
}

internal static class Program
{
    private static int Main()
    {
        var tree = new Tree(5);
        foreach (int value in new int[] { 3, 8, 1, 4, 9, 7 })
        {
            tree.Add(value);
        }

        foreach (int value in tree.Values())
        {
            if (value > 8)
            {
                break;
            }

            Console.WriteLine(value);
        }

        int sum = 0;
        tree.ForEach(value => sum += value);
        Console.WriteLine(sum);

        var chain = new Chain();
        Console.WriteLine(chain.Add() + chain.Add());
        return 0;
    }
}

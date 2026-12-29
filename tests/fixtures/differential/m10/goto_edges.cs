using System;
using System.Collections.Generic;

// goto in and out of sections, loops over collections and blocks with objects that are freed on the way.
sealed class Node(int value)
{
    public int Value = value;
}

static class Program
{
    static int Section(int value)
    {
        switch (value)
        {
            case 1:
                if (value > 0)
                {
                    goto common;
                }

                return -1;

            common:
                return 10;

            default:
                var node = new Node(value);
                if (node.Value > 5)
                {
                    goto large;
                }

                return node.Value;

            large:
                return node.Value * 2;
        }
    }

    static int Search(List<Node> nodes, int wanted)
    {
        int seen = 0;
        foreach (var node in nodes)
        {
            foreach (var other in nodes)
            {
                List<int> temporary = [node.Value, other.Value];
                seen += temporary.Count;
                if (node.Value + other.Value == wanted)
                {
                    goto done;
                }
            }
        }

        seen = -seen;
    done:
        nodes.Clear();
        return seen + nodes.Count;
    }

    static Node Choose(int value)
    {
        Node result;
        {
            var first = new Node(value);
            if (value > 1)
            {
                result = first;
                goto end;
            }

            result = new Node(-1);
        }

    end:
        ;
        return result;
    }

    static int Chain(int value)
    {
        if (value == 0)
        {
            goto first;
        }

        if (value == 1)
        {
            goto second;
        }

        return 100;
    first:
        value += 5;
        goto second;
    second:
    third:
        return value;
    }

    static void Main()
    {
        Console.WriteLine(Section(1) + " " + Section(3) + " " + Section(7));
        Console.WriteLine(Search([new Node(1), new Node(2), new Node(3)], 4));
        Console.WriteLine(Search([new Node(1), new Node(2)], 40));
        Console.WriteLine(Choose(1).Value + Choose(2).Value);
        Console.WriteLine($"{Chain(0)} {Chain(1)} {Chain(2)}");
    }
}

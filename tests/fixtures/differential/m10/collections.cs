using System;
using System.Collections.Generic;

// Collection expressions: arrays and lists of values, strings, structs and objects, which move in.
sealed class Node(int value)
{
    public int Value = value;
}

struct Pair
{
    public int A;
    public string? Name;
}

sealed class Holder
{
    public int[] Numbers = [1, 2];
    public List<string> Names = ["x"];
}

static class Program
{
    static int Say(int value)
    {
        Console.Write($"<{value}>");
        return value;
    }

    static int Sum(int[] numbers)
    {
        int sum = 0;
        foreach (int number in numbers)
        {
            sum += number;
        }

        return sum;
    }

    static List<Node> Nodes(int count)
    {
        if (count == 0)
        {
            return [];
        }

        return [new Node(count), new Node(count + 1)];
    }

    static int[] Empty() => [];

    static List<T> One<T>(T value) => [value];

    static void Main()
    {
        int[] numbers = [1, 2, 3];
        Console.WriteLine(numbers.Length + numbers[2]);
        Console.WriteLine(Sum([Say(4), Say(5), Say(6)]));
        Console.WriteLine(Empty().Length);
        byte[] bytes = [1, 255];
        long[] longs = [1, bytes[1], int.MaxValue + 1L];
        Console.WriteLine(longs[1] + longs[2]);
        string[] texts = ["a", $"b{numbers[0]}", "c" + "d"];
        Console.WriteLine(texts[0] + texts[1] + texts[2] + texts.Length);
        string?[] maybe = [null, "z"];
        Console.WriteLine(maybe[0] == null ? "none" : "some");
        Node?[] nodes = [new Node(1), null, new Node(3)];
        Console.WriteLine(nodes[2]!.Value);
        Pair[] pairs = [new Pair { A = 1, Name = "p" }, default];
        Console.WriteLine(pairs[0].Name);
        Console.WriteLine(pairs[1].A);

        List<int> list = [5, 6, 7, 8, 9];
        Console.WriteLine($"{list.Count} {list.Capacity}");
        list.Add(10);
        Console.WriteLine($"{list.Count} {list.Capacity}");
        List<int> none = [];
        Console.WriteLine($"{none.Count} {none.Capacity}");
        none.Add(1);
        Console.WriteLine(none.Capacity);
        List<string> words = ["one", texts[1], "three"];
        words[0] = "zero";
        foreach (string word in words)
        {
            Console.Write(word + " ");
        }

        Console.WriteLine();
        var node = new Node(20);
        List<Node> owned = [node, new Node(21)];
        Console.WriteLine(owned[0].Value + owned[1].Value);
        Console.WriteLine(Nodes(0).Count + Nodes(3)[1].Value);
        Console.WriteLine(One("solo")[0] + One(3)[0]);
        Console.WriteLine(One(new Node(8))[0].Value);
        List<List<int>> nested = [[1, 2], [], [3]];
        Console.WriteLine(nested[0][1] + nested[1].Count + nested[2][0]);
        int[]?[] rows = [[1], [2, 3]];
        Console.WriteLine(rows[1]![1]);
        var holder = new Holder();
        holder.Numbers = [7, 8, 9];
        Console.WriteLine(holder.Numbers.Length + holder.Names[0]);
        for (int i = 0; i < 3; i++)
        {
            List<Node> inner = [new Node(i), new Node(i * i)];
            if (i == 1)
            {
                continue;
            }

            Console.WriteLine(inner[1].Value);
        }
    }
}

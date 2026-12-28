using System;
using System.Collections.Generic;

sealed class Node
{
    public int Value;
    public Node? Next;
}

struct Point
{
    public int X;
    public int Y;
}

static class Extensions
{
    public static int Twice(this int value) => value * 2;

    public static string Quoted(this string text, char quote = '"') => $"{quote}{text}{quote}";

    public static int Sum(this Point point) => point.X + point.Y;

    public static int Product(this in Point point) => point.X * point.Y;

    public static void Move(this ref Point point, int by) => point.X += by;

    public static int Length(this Node node)
    {
        int count = 1;
        ref readonly Node? current = ref node.Next;
        while (current is not null)
        {
            count++;
            current = ref current.Next;
        }

        return count;
    }

    public static void Push(this Node node, int value)
    {
        node.Next = new Node { Value = value, Next = Take(ref node.Next) };
    }

    private static Node? Take(ref Node? place)
    {
        Node? taken = place;
        place = null;
        return taken;
    }

    // Lends a part of the object.
    public static Node First(this Node node) => node;

    public static int Total(this List<int> numbers)
    {
        int total = 0;
        foreach (int number in numbers)
        {
            total += number;
        }

        return total;
    }

    public static void AddTwice<T>(this List<T> list, T value) where T : unmanaged
    {
        list.Add(value);
        list.Add(value);
    }

    public static int LastIndex<T>(this T[] array) where T : unmanaged => array.Length - 1;

    public static int Both(this List<int> numbers, int[] others) => numbers.Total() + others.LastIndex();

    public static T Same<T>(this T value) => value;
}

static class Program
{
    static int Say(int value)
    {
        Console.Write($"{value} ");
        return value;
    }

    static void Main()
    {
        Console.WriteLine($"{3.Twice()} {Say(4).Twice().Twice()} {"a".Quoted()} {"b".Quoted('|')}");
        var point = new Point { X = 2, Y = 5 };
        point.Move(3);
        Console.WriteLine($"{point.Sum()} {point.Product()} {Extensions.Sum(point)}");

        var node = new Node { Value = 1 };
        node.Push(2);
        node.Push(3);
        Extensions.Push(node, 4);
        node.First().Push(5);
        node.First().Value++;
        Console.WriteLine($"{node.Length()} {node.Next!.Length()} {node.Value} {node.Next!.Value}");

        var list = new List<int>();
        list.AddTwice(Say(7));
        list.AddTwice(list.Count);
        Console.WriteLine($"{list.Total()} {list.Both(new int[4])} {new int[3].LastIndex()}");
        Node same = node.Same();
        Console.WriteLine($"{same.Length()} {5.Same()} {"s".Same()}");
    }
}

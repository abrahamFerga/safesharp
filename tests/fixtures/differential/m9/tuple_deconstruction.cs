using System;
using System.Collections.Generic;

sealed class Node
{
    public int Value;
    public Node? Next;
    public Node(int value) { Value = value; }
}

struct Point
{
    public int X;
    public int Y;
    public void Deconstruct(out int x, out int y) { x = X; y = Y; }
}

sealed class Person
{
    private readonly string _name;
    public Person(string name, int age) { _name = name; Age = age; }
    public int Age { get; set; }
    public string Name => _name;
    public void Deconstruct(out string name, out int age) { name = _name; age = Age; }
}

static class Program
{
    static int s(string text, int value) { Console.Write(text + " "); return value; }


    static (int, string) Pair() => (7, "seven");

    static void Swap(ref Node? a, ref Node? b) { (a, b) = (b, a); }

    static int Fibonacci(int n)
    {
        var (a, b) = (0, 1);
        for (int i = 0; i < n; i++)
        {
            (a, b) = (b, a + b);
        }

        return a;
    }

    static int Main()
    {
        int a = 1, b = 2, c = 3;
        (a, b, c) = (b, c, a);
        Console.WriteLine($"{a} {b} {c}");
        (a, a) = (5, 6);
        Console.WriteLine(a);
        Console.WriteLine(Fibonacci(30));

        int[] z = new int[] { 10, 20, 30 };
        (z[0], z[2]) = (z[2], z[0]);
        Console.WriteLine($"{z[0]} {z[1]} {z[2]}");
        int i = 0;
        (i, z[i]) = (1, 99);
        Console.WriteLine($"{i} {z[0]} {z[1]}");
        (z[s("i1", 0)], z[s("i2", 1)]) = (s("v1", 4), s("v2", 5));
        Console.WriteLine($"{z[0]} {z[1]}");

        var (n, text) = Pair();
        (_, string only) = Pair();
        (long wide, var _) = Pair();
        string? maybe;
        (n, maybe) = (n + 1, null);
        Console.WriteLine($"{n} {text} {only} {wide} {maybe == null}");
        var ((p, q), (r, _)) = ((1, "q"), (2.5, 'x'));
        Console.WriteLine($"{p} {q} {r == 2.5}");
        string x = "x", y = "y";
        (x, y) = (y + x, x);
        Console.WriteLine($"{x} {y}");

        var one = new Node(1);
        var two = new Node(2);
        (one, two) = (two, one);
        Console.WriteLine($"{one.Value} {two.Value}");
        Node? left = new Node(3);
        Node? right = null;
        Swap(ref left, ref right);
        Console.WriteLine($"{left == null} {right!.Value}");
        two.Next = new Node(8);
        (one.Next, two.Next) = (two.Next, one.Next);
        Console.WriteLine($"{one.Next!.Value} {two.Next == null}");

        var point = new Point { X = 3, Y = 4 };
        var (px, py) = point;
        (point.X, point.Y) = (point.Y, point.X);
        Console.WriteLine($"{px} {py} {point.X} {point.Y}");
        var person = new Person("Ada", 36);
        var (name, age) = person;
        (person.Age, age) = (age + 1, 0);
        Console.WriteLine($"{name} {age} {person.Age} {person.Name}");

        var list = new List<(string, int)> { ("a", 1), ("b", 2) };
        (list[0], list[1]) = (list[1], list[0]);
        foreach (var (key, number) in list) { Console.Write($"{key}{number} "); }
        foreach ((string key, long number) in list) { Console.Write($"{key}{number} "); }
        foreach (var (_, number) in list) { Console.Write(number); }
        var grid = new ((int, int), char)[2];
        grid[1] = ((1, 2), 'z');
        foreach (var ((gx, gy), letter) in grid) { Console.Write($" {gx}{gy}{(int)letter}"); }
        Console.WriteLine();
        for ((int lo, int hi) = (0, 5); lo < hi; (lo, hi) = (lo + 1, hi - 1)) { Console.Write($"{lo}-{hi} "); }
        Console.WriteLine();
        return 0;
    }
}

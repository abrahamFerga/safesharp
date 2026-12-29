using System;
using System.Collections.Generic;

sealed class Node { public int Value; public Node? Next; }

static class G<T> where T : unmanaged
{
    public static int Count(int n)
    {
        return Twice(n) + Inner<T>(default);

        static int Twice(int x) => x * 2;
        static int Inner<U>(U u) where U : unmanaged => 1;
    }
}

static class Program
{
    private static int Fact(int n) => n * 100;

    private static Node Longest(Node a, Node b)
    {
        int d = Depth(in a) - Depth(in b);
        return Pick(a, b, d >= 0);

        static int Depth(in Node? node)
        {
            int depth = 0;
            Step(ref depth, in node);
            return depth;

            static void Step(ref int depth, in Node? node)
            {
                if (node is null) return;
                depth++;
                Step(ref depth, in node.Next);
            }
        }

        static Node Pick(Node x, Node y, bool first) => first ? x : y;
    }

    static void Main()
    {
        const int Factor = 3;
        int Fact(int n) => n <= 1 ? 1 : n * Fact(n - 1);
        bool IsEven(int n) => n == 0 || IsOdd(n - 1);
        bool IsOdd(int n) => n != 0 && IsEven(n - 1);
        static int Scale(int x) => x * Factor;
        static T Same<T>(T value) => value;
        static void Fill(ref List<string> texts, string text = "x") { texts.Add(text); }
        ref int First(ref int[] a) => ref a[0];

        Console.WriteLine($"{Fact(5)} {IsEven(10)} {IsOdd(7)} {Scale(4)} {Same("s")} {Same(4)}");
        var texts = new List<string>();
        Fill(ref texts);
        Fill(text: "b", texts: ref texts);
        Console.WriteLine($"{texts.Count} {texts[1]}");
        int[] a = new int[2];
        First(ref a) = 9;
        First(ref a)++;
        Console.WriteLine(a[0]);
        Console.WriteLine(Longest(new Node { Value = 1 }, new Node { Value = 2, Next = new Node() }).Value);
        Console.WriteLine(G<int>.Count(4) + G<long>.Count(5));
        for (int i = 0; i < 2; i++)
        {
            Console.WriteLine(Local(i));
            int Local(int x) => x + 1;
        }
        { int Local(int x) => x + 100; Console.WriteLine(Local(1)); }
        Node node = Same(new Node { Value = 8 });
        Console.WriteLine(node.Value);
    }
}

using System;

sealed class Node(int value)
{
    public int Value = value;
}

static class Extensions
{
    public static int Eat<T>(this T value) => 1;
}

static class Program
{
    static void Main()
    {
        Node? node = new Node(1);
        Console.WriteLine(node?.Eat() ?? 0);
        Console.WriteLine(node?.Value ?? 0);
    }
}

using System;
using System.Collections.Generic;
using SafeSharp;

sealed class Node
{
    public int Value;
    public Node? Next;
    public Node(int value, Node? next = null) { Value = value; Next = next; }
    public void Raise() { Value++; }
    public int Sum() => Next == null ? Value : Value + Next.Sum();
}

static class Program
{
    static void Raise(ref int value) { value += 10; }

    static void Change(ref Result<Node, int> result)
    {
        if (result is Ok<Node> ok) { ok.Value.Raise(); }
    }

    static void Main()
    {
        Result<Node, int> result = new Ok<Node>(new Node(1));
        if (result is Ok<Node> ok)
        {
            ok.Value.Value = 5;
            ok.Value.Raise();
            Raise(ref ok.Value.Value);
            ref int value = ref ok.Value.Value;
            value *= 2;
            ok.Value.Next = new Node(6);
            ok.Value.Next.Raise();
            Console.WriteLine($"{ok.Value.Value} {ok.Value.Next.Value}");
        }

        Change(ref result);
        if (result is Ok<Node> again) { Console.WriteLine(again.Value.Sum()); }
        Console.WriteLine(result.Unwrap().Value);

        Option<List<int>> option = new Some<List<int>>(new List<int> { 1, 2 });
        if (option is Some<List<int>> some)
        {
            some.Value.Add(3);
            some.Value[0] = 7;
            foreach (int number in some.Value) { Console.Write($"{number} "); }
        }

        Console.WriteLine(option.Unwrap().Count);

        Result<int, Node> failed = new Err<Node>(new Node(3));
        if (failed is Err<Node> err) { err.Error.Raise(); }
        Console.WriteLine(failed.UnwrapErr().Value);
    }
}

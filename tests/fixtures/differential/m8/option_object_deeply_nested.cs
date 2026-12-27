using System;
using SafeSharp;

sealed class Node { public int Value = 3; }

static class Program
{
    static void Main()
    {
        Option<Option<Option<Option<Option<Option<Option<Option<Option<Option<Option<Option<Option<Option<Option<Option<Option<Option<Option<Option<Option<Option<Option<Option<Option<Option<Option<Option<Option<Option<Option<Option<Option<Option<Option<Option<Option<Option<Option<Option<Node>>>>>>>>>>>>>>>>>>>>>>>>>>>>>>>>>>>>>>>> option = new None();
        Console.WriteLine(option.IsSome);
        Option<Option<Option<Node>>> three = new Some<Option<Option<Node>>>(new Some<Option<Node>>(new Some<Node>(new Node())));
        Console.WriteLine(three.Unwrap().Unwrap().Unwrap().Value);
    }
}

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

sealed class Stock<T>
{
    private Option<List<T>> _items;
    public Stock() { _items = new None(); }
    public int Count => _items is Some<List<T>> some ? some.Value.Count : -1;

    public void Add(T item)
    {
        if (_items is Some<List<T>> some) { some.Value.Add(item); return; }
        var items = new List<T>();
        items.Add(item);
        _items = new Some<List<T>>(items);
    }

    public Result<List<T>, string> TakeAll()
    {
        if (_items.IsNone) { return new Err<string>("nothing in stock"); }
        List<T> items = _items.Unwrap();
        _items = new None();
        return new Ok<List<T>>(items);
    }
}

static class Program
{
    static Option<Stock<T>> StockOf<T>(T item)
    {
        var stock = new Stock<T>();
        stock.Add(item);
        return new Some<Stock<T>>(stock);
    }

    static T Or<T>(Result<T, int> result, T other) where T : unmanaged => result is Ok<T> ok ? ok.Value : other;

    static void Main()
    {
        var numbers = StockOf(3).Unwrap();
        numbers.Add(4);
        Console.WriteLine($"{numbers.Count} {numbers.TakeAll().Unwrap()[1]} {numbers.Count} {numbers.TakeAll().UnwrapErr()}");

        var nodes = StockOf(new Node(5)).Unwrap();
        nodes.Add(new Node(6));
        if (nodes.TakeAll() is Ok<List<Node>> all)
        {
            all.Value[0].Raise();
            foreach (var node in all.Value) { Console.Write($"{node.Value} "); }
        }

        Console.WriteLine(nodes.Count);
        Console.WriteLine($"{Or(new Ok<int>(1), 2)} {Or(new Err<int>(1), 2)} {Or(new Err<int>(1), 'c')}");
    }
}

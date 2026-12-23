using System;

sealed class Node<T>
{
    public int Id;
    public T Value { get; }
    public Node<T>? Next;
    public Node(int id, T value, Node<T>? next) { Id = id; Value = value; Next = next; }
}

sealed class Item
{
    public int Number;
    public Item(int number) { Number = number; }
}

sealed class Chain<T>
{
    private Node<T>? _head;
    private T _none;
    public Chain(T none) { _none = none; }

    public void Add(int id, T value)
    {
        Node<T>? next = _head;
        _head = null;
        _head = new Node<T>(id, value, next);
    }

    public T Find(int id)
    {
        ref Node<T>? node = ref _head;
        while (node != null)
        {
            if (node.Id == id)
            {
                return node.Value;
            }

            node = ref node.Next;
        }

        return _none;
    }
}

static class Program
{
    static int Read(in Chain<int> chain) => chain.Find(1) + chain.Find(3);

    static int Read(in Chain<Item> chain) => chain.Find(1).Number + chain.Find(3).Number;

    static int Main()
    {
        var numbers = new Chain<int>(1000);
        numbers.Add(1, 10);
        numbers.Add(2, 20);
        Console.WriteLine(Read(in numbers));

        var items = new Chain<Item>(new Item(50));
        items.Add(1, new Item(5));
        items.Add(2, new Item(6));
        items.Find(1).Number += 2;
        Console.WriteLine(Read(in items));
        return items.Find(2).Number;
    }
}

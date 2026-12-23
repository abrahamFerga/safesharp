using System;

sealed class Item
{
    public int Value;
    public Item(int value) { Value = value; }
}

sealed class Node<T>
{
    public T Value;
    public Node<T>? Next;
    public Node(T value, Node<T>? next) { Value = value; Next = next; }
}

sealed class Chain<T>
{
    private Node<T>? _head;

    public void Push(T value)
    {
        Node<T>? rest = _head;
        _head = new Node<T>(value, rest);
    }

    public T? At(int i)
    {
        ref Node<T>? node = ref _head;
        while (node != null && i > 0)
        {
            node = ref node.Next;
            i--;
        }

        if (node == null)
        {
            return default;
        }

        return node.Value;
    }
}

static class Program
{
    static bool IsMissing<T>(in Chain<T> chain, int i) => chain.At(i) == null;

    static int Main()
    {
        var items = new Chain<Item>();
        items.Push(new Item(1));
        items.Push(new Item(2));
        Console.WriteLine($"{IsMissing(in items, 1)} {IsMissing(in items, 2)}");
        items.At(1)!.Value += 10;

        var numbers = new Chain<int>();
        numbers.Push(3);
        numbers.Push(4);
        Console.WriteLine($"{IsMissing(in numbers, 1)} {IsMissing(in numbers, 2)}");
        return items.At(1)!.Value * 10 + numbers.At(0) + numbers.At(2);
    }
}

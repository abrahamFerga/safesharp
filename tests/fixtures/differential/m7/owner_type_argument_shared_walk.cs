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

sealed class Tree<T>
{
    public T? Value;
    public Tree<T>? Left;
    public Tree<T>? Right;
}

static class Program
{
    static int Length<T>(in Node<T>? list)
    {
        int length = 0;
        ref readonly Node<T>? node = ref list;
        while (node != null)
        {
            length++;
            node = ref node.Next;
        }

        return length;
    }

    static int Filled<T>(in Tree<T>? tree)
    {
        if (tree == null)
        {
            return 0;
        }

        return (tree.Value == null ? 0 : 1) + Filled(in tree.Left) + Filled(in tree.Right);
    }

    static int Main()
    {
        Node<Item>? items = null;
        Node<int>? numbers = null;
        for (int i = 1; i <= 4; i++)
        {
            items = new Node<Item>(new Item(i), items);
            numbers = new Node<int>(i, numbers);
        }

        Tree<Item>? tree = new Tree<Item> { Value = new Item(1), Left = new Tree<Item>(), Right = new Tree<Item> { Value = new Item(2) } };
        Tree<int>? values = new Tree<int> { Left = new Tree<int> { Value = 3 } };
        Console.WriteLine($"{Length(in items)} {Length(in numbers)}");
        Console.WriteLine($"{Filled(in tree)} {Filled(in values)}");
        return items!.Value.Value;
    }
}

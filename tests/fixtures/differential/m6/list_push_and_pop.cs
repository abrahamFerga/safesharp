using System;

sealed class Node
{
    public int Value;
    public Node? Next;

    public Node(int value) { Value = value; }
}

sealed class Stack
{
    private Node? _head;

    public void Push(int value)
    {
        var node = new Node(value);
        node.Next = _head;
        _head = node;
    }

    public bool TryPop(ref int value)
    {
        var node = _head;
        if (node == null)
        {
            return false;
        }

        _head = node.Next;
        value = node.Value;
        return true;
    }
}

static class Program
{
    static int Main()
    {
        var stack = new Stack();
        for (int i = 1; i <= 4; i++)
        {
            stack.Push(i * i);
        }

        int value = 0;
        while (stack.TryPop(ref value))
        {
            Console.WriteLine(value);
        }

        return stack.TryPop(ref value) ? -1 : value;
    }
}

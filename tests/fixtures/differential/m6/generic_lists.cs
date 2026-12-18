using System;

struct Point { public int X; public int Y; }

sealed class Node<T> where T : unmanaged
{
    public T Value;
    public Node<T>? Next;

    public Node(T value, Node<T>? next) { Value = value; Next = next; }
}

sealed class Queue<T> where T : unmanaged
{
    private Node<T>? _out;
    private Node<T>? _in;

    public int Count { get; private set; }

    public void Enqueue(T value)
    {
        _in = new Node<T>(value, _in);
        Count++;
    }

    public T Dequeue(T other)
    {
        if (_out == null)
        {
            var node = _in;
            _in = null;
            while (node != null)
            {
                var next = node.Next;
                node.Next = _out;
                _out = node;
                node = next;
            }
        }

        var first = _out;
        if (first == null)
        {
            return other;
        }

        _out = first.Next;
        Count--;
        return first.Value;
    }
}

static class Program
{
    static T Last<T>(in Node<T>? list, T other) where T : unmanaged
    {
        T last = other;
        for (ref readonly Node<T>? node = ref list; node != null; node = ref node.Next)
        {
            last = node.Value;
        }

        return last;
    }

    static int Main()
    {
        var numbers = new Queue<long>();
        var points = new Queue<Point>();
        for (int i = 0; i < 5; i++)
        {
            numbers.Enqueue(10_000_000_000 + i);
            points.Enqueue(new Point { X = i, Y = -i });
            if (i % 2 == 1)
            {
                Console.WriteLine(numbers.Dequeue(0));
            }
        }

        while (numbers.Count > 0)
        {
            Console.WriteLine(numbers.Dequeue(-1));
        }

        Console.WriteLine(numbers.Dequeue(-1));
        points.Dequeue(default);
        Console.WriteLine(points.Dequeue(default).Y);
        Node<char>? chars = new Node<char>('a', new Node<char>('b', new Node<char>('c', null)));
        Console.WriteLine(Last(in chars, '?'));
        chars = null;
        Console.WriteLine(Last(in chars, 'x'));
        return points.Count;
    }
}

using System;

namespace SearchTree;

// Reads one command per line: "+ 5 70" stores the value 70 for the key 5, "? 5" looks it up, "- 5" removes it, and
// "=" writes everything in order. The entries are in a balanced tree (AVL), whose nodes own their children.
internal static class Program
{
    private static int Main()
    {
        var tree = new Tree();
        var input = new Reader();
        int unknown = 0;
        while (input.MoveToNextLine())
        {
            char command = input.ReadSymbol();
            if (command == '+')
            {
                long key = input.ReadNumber();
                tree.Set(key, input.ReadNumber());
            }
            else if (command == '-')
            {
                long key = input.ReadNumber();
                string result = tree.Remove(key) ? "removed" : "is not there";
                Console.WriteLine($"{key} {result}");
            }
            else if (command == '?')
            {
                long key = input.ReadNumber();
                if (tree.TryFind(key, out long value))
                {
                    Console.WriteLine($"{key} has {value}");
                }
                else
                {
                    Console.WriteLine($"{key} is not there");
                }
            }
            else if (command == '=')
            {
                Console.Write($"{tree.Count} entries, height {tree.Height}:");
                tree.Write();
                Console.WriteLine();
            }
            else if (command != '\0')
            {
                Console.WriteLine($"unknown command '{command}'");
                unknown++;
            }
        }

        return unknown;
    }
}

internal sealed class Tree
{
    private Node? _root;

    public int Count { get; private set; }

    public int Height => Node.HeightOf(in _root);

    public void Set(long key, long value)
    {
        if (Insert(ref _root, key, value))
        {
            Count++;
        }
    }

    public bool TryFind(long key, out long value)
    {
        // A reference that goes down the tree. Nothing is moved or copied.
        ref readonly Node? place = ref _root;
        while (place != null && place.Key != key)
        {
            if (key < place.Key)
            {
                place = ref place.Left;
            }
            else
            {
                place = ref place.Right;
            }
        }

        value = place == null ? 0 : place.Value;
        return place != null;
    }

    public bool Remove(long key)
    {
        bool isRemoved = Remove(ref _root, key);
        if (isRemoved)
        {
            Count--;
        }

        return isRemoved;
    }

    public void Write()
    {
        if (_root != null)
        {
            _root.Write();
        }
    }

    private static bool Insert(ref Node? place, long key, long value)
    {
        if (place == null)
        {
            place = new Node(key, value);
            return true;
        }

        if (key == place.Key)
        {
            place.Value = value;
            return false;
        }

        bool isNew = key < place.Key ? Insert(ref place.Left, key, value) : Insert(ref place.Right, key, value);
        Balance(ref place);
        return isNew;
    }

    private static bool Remove(ref Node? place, long key)
    {
        if (place == null)
        {
            return false;
        }

        bool isRemoved = true;
        if (key < place.Key)
        {
            isRemoved = Remove(ref place.Left, key);
        }
        else if (key > place.Key)
        {
            isRemoved = Remove(ref place.Right, key);
        }
        else if (place.Left == null)
        {
            place = place.Right;
        }
        else
        {
            // The largest key before this one takes its place. The removed node is freed with the assignment.
            var last = TakeLast(ref place.Left);
            if (last != null)
            {
                last.Left = place.Left;
                last.Right = place.Right;
            }

            place = last;
        }

        Balance(ref place);
        return isRemoved;
    }

    // Takes the node with the largest key out of a part of the tree.
    private static Node? TakeLast(ref Node? place)
    {
        if (place == null)
        {
            return null;
        }

        if (place.Right != null)
        {
            var last = TakeLast(ref place.Right);
            Balance(ref place);
            return last;
        }

        var node = place;
        place = node.Left;
        node.Left = null;
        return node;
    }

    private static void Balance(ref Node? place)
    {
        if (place == null)
        {
            return;
        }

        int difference = Node.HeightOf(in place.Left) - Node.HeightOf(in place.Right);
        if (difference > 1)
        {
            if (place.Left != null && Node.HeightOf(in place.Left.Left) < Node.HeightOf(in place.Left.Right))
            {
                RotateLeft(ref place.Left);
            }

            RotateRight(ref place);
        }
        else if (difference < -1)
        {
            if (place.Right != null && Node.HeightOf(in place.Right.Right) < Node.HeightOf(in place.Right.Left))
            {
                RotateRight(ref place.Right);
            }

            RotateLeft(ref place);
        }
        else
        {
            place.UpdateHeight();
        }
    }

    private static void RotateLeft(ref Node? place)
    {
        var node = place;
        if (node == null)
        {
            return;
        }

        var top = node.Right;
        if (top != null)
        {
            node.Right = top.Left;
            node.UpdateHeight();
            top.Left = node;
            top.UpdateHeight();
            place = top;
        }
        else
        {
            place = node;
        }
    }

    private static void RotateRight(ref Node? place)
    {
        var node = place;
        if (node == null)
        {
            return;
        }

        var top = node.Left;
        if (top != null)
        {
            node.Left = top.Right;
            node.UpdateHeight();
            top.Right = node;
            top.UpdateHeight();
            place = top;
        }
        else
        {
            place = node;
        }
    }
}

internal sealed class Node
{
    public readonly long Key;
    public long Value;
    public Node? Left;
    public Node? Right;
    private int _height = 1;

    public Node(long key, long value)
    {
        Key = key;
        Value = value;
    }

    public static int HeightOf(in Node? node) => node == null ? 0 : node._height;

    public void UpdateHeight()
    {
        int left = HeightOf(in Left);
        int right = HeightOf(in Right);
        _height = (left > right ? left : right) + 1;
    }

    public void Write()
    {
        if (Left != null)
        {
            Left.Write();
        }

        Console.Write($" {Key}={Value}");
        if (Right != null)
        {
            Right.Write();
        }
    }
}

// Reads numbers and symbols that are separated by spaces.
internal sealed class Reader
{
    private int _next = '\n';

    // Skips the rest of the current line. Returns false at the end of the input.
    public bool MoveToNextLine()
    {
        while (_next >= 0 && _next != '\n')
        {
            _next = Console.Read();
        }

        if (_next < 0)
        {
            return false;
        }

        _next = Console.Read();
        return _next >= 0;
    }

    // Returns the character 0 at the end of the line.
    public char ReadSymbol()
    {
        SkipSpaces();
        if (_next < 0 || _next == '\n')
        {
            return '\0';
        }

        char symbol = (char)_next;
        _next = Console.Read();
        return symbol;
    }

    public long ReadNumber()
    {
        SkipSpaces();
        bool isNegative = _next == '-';
        if (isNegative)
        {
            _next = Console.Read();
        }

        long number = 0;
        while (_next >= '0' && _next <= '9')
        {
            number = number * 10 + (_next - '0');
            _next = Console.Read();
        }

        return isNegative ? -number : number;
    }

    private void SkipSpaces()
    {
        while (_next == ' ' || _next == '\r')
        {
            _next = Console.Read();
        }
    }
}

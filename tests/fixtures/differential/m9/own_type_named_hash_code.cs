using System;

// Types of the program with the name of a type of the library, and with an object as type argument.
interface IGet
{
    int Size();
}

sealed class Node
{
    public int Value = 4;
}

sealed class HashCode<T> : IGet
{
    public T? Item;

    public int Size()
    {
        int size = Item is null ? 0 : 3;
        Item = default;
        return size;
    }
}

interface HashCode<T, TSize>
{
    TSize Size(T x);
}

readonly struct Doubles : HashCode<int, int>
{
    public int Size(int x) => x * 2;
}

static class Program
{
    static int Measure<T>(T code) where T : unmanaged, HashCode<int, int> => code.Size(21);

    static void Main()
    {
        var h = new HashCode<Node> { Item = new Node() };
        Console.WriteLine(h.Size());
        Console.WriteLine(h.Size());
        Console.WriteLine(Measure(new Doubles()));
    }
}

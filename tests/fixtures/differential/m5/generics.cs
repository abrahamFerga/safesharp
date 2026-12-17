using System;

struct Option<T> where T : unmanaged
{
    public readonly bool HasValue;
    private readonly T _value;
    public Option(T value) { HasValue = true; _value = value; }
    public T Or(T other) => HasValue ? _value : other;
}

struct Pair<TFirst, TSecond>
    where TFirst : unmanaged
    where TSecond : unmanaged
{
    public TFirst First;
    public TSecond Second;
    public Pair(TFirst first, TSecond second) { First = first; Second = second; }
    public Pair<TSecond, TFirst> Swapped() => new(Second, First);
}

sealed class Stack<T> where T : unmanaged
{
    private T[] _items = new T[2];
    public int Count { get; private set; }

    public void Push(T item)
    {
        if (Count == _items.Length)
        {
            var larger = new T[Count * 2];
            for (int i = 0; i < Count; i++) larger[i] = _items[i];
            _items = larger;
        }

        _items[Count] = item;
        Count++;
    }

    public Option<T> Pop()
    {
        if (Count == 0) return default;
        Count--;
        return new(_items[Count]);
    }

    public T this[int index] { get => _items[index]; set => _items[index] = value; }
}

enum Suit : byte { Hearts = 1, Spades = 200 }

static class Program
{
    static T Last<T>(in T[] items) where T : unmanaged => items[items.Length - 1];
    static void Swap<T>(ref T a, ref T b) where T : unmanaged { T t = a; a = b; b = t; }
    static T[] Repeat<T>(T value, int count) where T : unmanaged
    {
        var result = new T[count];
        for (int i = 0; i < count; i++) result[i] = value;
        return result;
    }

    static int Depth<T>(int n) where T : unmanaged => n == 0 ? 0 : 1 + Depth<T>(n - 1);

    static int Main()
    {
        var numbers = new Stack<long>();
        for (int i = 0; i < 5; i++) numbers.Push(i * 10000000000L);
        numbers[0] += 5;
        Console.WriteLine($"{numbers.Count} {numbers.Pop().Or(-1)} {numbers[0]}");
        while (numbers.Pop().HasValue) { }
        Console.WriteLine(numbers.Pop().Or(-1));

        var pairs = new Stack<Pair<char, double>>();
        pairs.Push(new('x', 1.5));
        pairs.Push(new('y', 2.5));
        var top = pairs.Pop().Or(default).Swapped();
        Console.WriteLine($"{top.Second} {(int)(top.First * 10)}");

        int[] a = { 1, 2, 3 };
        Console.WriteLine(Last(in a));
        int first = 8, second = 9;
        Swap(ref first, ref second);
        Console.WriteLine($"{first}{second}");
        bool yes = true, no = false;
        Swap(ref yes, ref no);
        Console.WriteLine($"{yes} {no}");
        var suits = Repeat(Suit.Spades, 3);
        Console.WriteLine((int)Last<Suit>(in suits));
        Console.WriteLine(Repeat(new Pair<int, Pair<byte, bool>>(1, new(255, true)), 2)[1].Second.First);
        return Depth<short>(7);
    }
}

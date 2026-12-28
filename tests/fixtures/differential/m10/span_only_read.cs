using System;
using SafeSharp;

sealed class Buffer
{
    private int[] _items = { 1, 2, 3, 4 };
    private int _count = 3;
    private string _text = "hello world";

    public ReadOnlySpan<int> Used => _items.AsSpan(0, _count);
    public ReadOnlySpan<int> Tail => _items.AsSpan(1).Slice(0, _count - 1);
    public ReadOnlySpan<char> Word => _text.AsSpan(6);
    public int Sum => Total(_items.AsSpan(0, _count));
    public bool Has(int value) => _items.AsSpan(0, _count).Contains(value);
    public int[] Copy() => _items.AsSpan(0, _count).ToArray();
    public void Add(int value) { _items[_count] = value; _count++; }

    public static int Total(ReadOnlySpan<int> values)
    {
        int total = 0;
        foreach (int value in values)
            total += value;
        return total;
    }
}

static class Program
{
    static int Read(in Buffer buffer) => Buffer.Total(buffer.Used) + Buffer.Total(buffer.Tail) + buffer.Sum + (buffer.Has(2) ? 100 : 0);

    static ReadOnlySpan<int> Longer(ReadOnlySpan<int> left, ReadOnlySpan<int> right) => left.Length >= right.Length ? left : right;

    static void Main()
    {
        var buffer = new Buffer();
        ReadOnlySpan<int> used = buffer.Used;
        ReadOnlySpan<int> tail = buffer.Tail;
        Console.WriteLine($"{used.Length} {tail[0]} {Read(in buffer)} {Longer(used, tail).Length} {buffer.Word.ToString()}");
        buffer.Add(9);
        Console.WriteLine($"{buffer.Used.Length} {buffer.Copy()[3]}");

        int[] a = { 1, 2, 3 };
        int[] b = { 4, 5 };
        for (int n = 0; n < 2; n++)
        {
            Span<int> chosen = n == 0 ? a : b;
            chosen[0] += 10 + chosen.Length;
            (n == 0 ? b : a).AsSpan(1)[0] = n;
            ReadOnlySpan<int> first = a.AsSpan(1).Slice(1);
            ReadOnlySpan<int> second = a.AsSpan(0, 1);
            Console.WriteLine($"{first[0]} {second[0]} {b[1]}");
        }

        Console.WriteLine(a.Length + b.Length);
    }
}

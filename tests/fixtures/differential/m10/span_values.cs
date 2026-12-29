using System;
using System.Collections.Generic;
using SafeSharp;

struct Entry
{
    public string? Name;
    public int Count;
}

enum Color
{
    Red,
    Green,
}

sealed class Table
{
    private readonly int[] _cells;
    private readonly int _width;

    public Table(int width, ReadOnlySpan<int> cells)
    {
        _width = width;
        _cells = cells.ToArray();
    }

    public Span<int> Row(int y) => _cells.AsSpan(y * _width, _width);

    public ReadOnlySpan<int> this[int y] => _cells.AsSpan(y * _width, _width);

    public void Swap(int first, int second)
    {
        Spans.Split(_cells, second * _width, out var before, out var after);
        Span<int> a = before.Slice(first * _width, _width);
        Span<int> b = after.Slice(0, _width);
        for (int i = 0; i < a.Length; i++)
        {
            int kept = a[i];
            a[i] = b[i];
            b[i] = kept;
        }
    }
}

static class Program
{
    static void Merge(Span<int> items, Span<int> room)
    {
        if (items.Length < 2)
        {
            return;
        }

        int middle = items.Length / 2;
        Spans.Split(items, middle, out var left, out var right);
        Merge(left, room);
        Merge(right, room);
        int l = 0;
        int r = 0;
        int at = 0;
        while (l < left.Length || r < right.Length)
        {
            if (r == right.Length || (l < left.Length && left[l] <= right[r]))
            {
                room[at] = left[l];
                l++;
            }
            else
            {
                room[at] = right[r];
                r++;
            }

            at++;
        }

        room.Slice(0, at).CopyTo(items);
    }

    static List<string> Words(ReadOnlySpan<char> text)
    {
        var words = new List<string>();
        while (true)
        {
            int end = text.IndexOf(' ');
            if (end < 0)
            {
                words.Add(text.ToString());
                return words;
            }

            if (end > 0)
            {
                words.Add(new string(text.Slice(0, end)));
            }

            text = text.Slice(end + 1);
        }
    }

    static int Depth(Span<int> s, int n)
    {
        Span<int> local = stackalloc int[2];
        local[0] = n;
        if (n == 0)
        {
            return s.Length > 0 ? s[0] : 0;
        }

        return local[0] + Depth(n % 2 == 0 ? s : local, n - 1);
    }

    static int Main()
    {
        int[] data = { 5, 2, 8, 1, 9, 3, 7 };
        int[] buffer = new int[data.Length];
        Merge(data, buffer);
        foreach (int x in data)
        {
            Console.Write($"{x},");
        }

        Console.WriteLine();
        var table = new Table(2, [1, 2, 3, 4, 5, 6]);
        table.Swap(0, 2);
        table.Row(1)[0] = 9;
        Console.WriteLine($"{table[0][0]} {table[1][0]} {table[2][1]}");
        foreach (string word in Words("the quick  brown fox"))
        {
            Console.WriteLine(word);
        }

        Entry[] entries = new Entry[2];
        Span<Entry> e = entries;
        e[0].Name = 1.ToString() + "st";
        e[1] = e[0];
        e[1].Count++;
        e[0].Name = null;
        Console.WriteLine((e[1].Name ?? "?") + e[1].Count + (e[0].Name ?? "none"));
        e.Fill(new Entry { Name = 2.ToString() + "nd", Count = 5 });
        Entry[] copied = e.ToArray();
        e.Clear();
        Console.WriteLine((copied[1].Name ?? "?") + (entries[0].Name ?? "none"));
        string?[] texts = { "a", null, 3.ToString() };
        Span<string?> t = texts;
        Console.WriteLine(t.IndexOf("3") + t.IndexOf((string?)null));
        string?[] same = t.ToArray();
        Console.WriteLine(t.SequenceEqual(same));
        t.Clear();
        Console.WriteLine(texts[0] == null);
        ReadOnlySpan<double> d = [0.0, double.NaN, 2.5];
        Console.WriteLine($"{d.IndexOf(double.NaN)} {d.Contains(-0.0)} {d.SequenceEqual([-0.0, double.NaN, 2.5])}");
        Span<Color> colors = new Color[3];
        colors[1] = Color.Green;
        int green = 0;
        foreach (Color c in colors)
        {
            green += c == Color.Green ? 1 : 0;
        }

        Console.WriteLine(green);
        Console.WriteLine(Depth(data, 5));
        Span<int> last = default;
        for (int i = 0; i < 3; i++)
        {
            last = i == 1 ? last : data.AsSpan(i);
        }

        last[0]++;
        Console.WriteLine(data[2]);
        Span<int> empty = stackalloc int[0];
        Console.WriteLine(empty.Length + new int[0].AsSpan().Length);
        Span<byte> bytes = stackalloc byte[3];
        "abc"u8.CopyTo(bytes);
        bytes[0]++;
        Console.WriteLine(bytes[0] + bytes[2]);
        try1(bytes);
        return 0;
    }

    static void try1(ReadOnlySpan<byte> b) => Console.WriteLine(b.IndexOf((byte)'c'));
}

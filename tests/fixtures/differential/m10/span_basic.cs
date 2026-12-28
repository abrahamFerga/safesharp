using System;

static class Program
{
    static int Sum(ReadOnlySpan<int> s)
    {
        int total = 0;
        foreach (int x in s)
        {
            total += x;
        }

        return total;
    }

    static void Double(Span<int> s)
    {
        for (int i = 0; i < s.Length; i++)
        {
            s[i] *= 2;
        }
    }

    static ReadOnlySpan<int> Middle(ReadOnlySpan<int> s) => s.Slice(1, s.Length - 2);

    static Span<int> Rest(Span<int> s) => s.Slice(1);

    static int SumOfRest(ReadOnlySpan<int> s)
    {
        int total = 0;
        while (!s.IsEmpty)
        {
            total += s[0];
            s = s.Slice(1);
        }

        return total;
    }

    static ReadOnlySpan<int> Table => [1, 2, 3];

    static void Print(ReadOnlySpan<int> s)
    {
        foreach (int x in s)
        {
            Console.Write(x);
            Console.Write(' ');
        }

        Console.WriteLine();
    }

    static int Main()
    {
        int[] a = { 1, 2, 3, 4, 5 };
        Console.WriteLine(Sum(a));
        Console.WriteLine(Sum(a.AsSpan(1, 2)));
        Double(a);
        Double(a.AsSpan(3));
        Print(a);
        Print(Middle(a));
        Print(Rest(a));
        Rest(Rest(a))[0] = 100;
        Console.WriteLine(SumOfRest(a));
        Span<int> s = a;
        s = s.Slice(1);
        s[0]++;
        foreach (ref int x in s)
        {
            x += 1;
        }

        Print(s);
        ref int last = ref s[s.Length - 1];
        last = 7;
        Console.WriteLine(a[4]);
        Print(Table);
        Print([a[0], a[1], 9]);
        Print([]);
        Print(default);
        Span<int> memory = stackalloc int[4];
        memory[1] = 3;
        Print(memory);
        Span<int> small = a.Length < 3 ? stackalloc int[2] : new int[a.Length];
        small.Fill(4);
        Print(small);
        small.Clear();
        Print(small);
        Table.CopyTo(small);
        Print(small);
        Console.WriteLine(Table.TryCopyTo(small.Slice(3)));
        int[] copy = small.ToArray();
        copy[0] = 50;
        Print(copy);
        Console.WriteLine(small.IndexOf(3));
        Console.WriteLine(small.Contains(8));
        Console.WriteLine(Table.SequenceEqual(small.Slice(0, 3)));
        SafeSharp.Spans.Split(small, 2, out var first, out var second);
        first[0] = second[0];
        second[1] = first[1];
        second.Slice(1).CopyTo(first);
        Print(small);
        return 0;
    }
}

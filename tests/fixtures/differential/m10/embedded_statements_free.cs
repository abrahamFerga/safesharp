using System;
using System.Collections.Generic;
using SafeSharp;

sealed class Guard : IDisposable
{
    private int _id;
    public Guard(int id) { _id = id; Console.Write($"+{id} "); }
    public int Id => _id;
    public void Dispose() { Console.Write($"-{_id} "); }
}

static class Program
{
    static string Name(int n) => "n" + n;
    static int Length(ReadOnlySpan<char> text) => text.Length;
    static bool Find(int n, out string found) { found = Name(n); return n % 2 == 0; }
    static Option<string> Known(string? name) => name == null ? new None() : new Some<string>(name + "k");
    static int Zero(ref int n) { n++; return 0; }

    static void Main()
    {
        int total = 0;
        string last = "";
        for (int i = 0; i < 4; i++, last = Name(i), total += Length(Name(i * 100)))
            if (i % 2 == 0)
                total += Length(Name(i));
            else if (Find(i + 1, out string found))
                last = found + Name(i);
            else
                total += Name(i).AsSpan(1).IndexOf('1');
        Console.WriteLine($"{total} {last}");

        int k = 0;
        while (k < 3)
            using (var guard = new Guard(k))
                k += guard.Id + Name(k).AsSpan().Length - 1;
        Console.WriteLine(k);

        do
            last = last.Length > 4 ? Name(k) : last + Name(k);
        while (Length(last) > 9 && k-- > 0);
        Console.WriteLine(last);

        foreach (string part in new List<string> { "a", "bb", "ccc" })
            if (Name(part.Length).AsSpan(1).Contains('2'))
                Console.WriteLine(Name(part.Length) + part);

        string?[] names = { Name(1), null };
        foreach (string? name in names)
            if (Known(name) is Some<string> known)
                Console.WriteLine(known.Value + Name(0) + "!");
            else
                Console.WriteLine(Name(Zero(ref k)) + "?");

        if (total > 0)
            for (int i = 0; i < 2; i++)
                Console.Write(new int[] { i, k }.AsSpan(1)[0] + Name(i) + " ");
        Console.WriteLine();
    }
}

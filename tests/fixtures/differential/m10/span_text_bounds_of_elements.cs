using System;
using System.Collections.Generic;

struct Counter
{
    public string? Text;
    public int Count;

    public int Next()
    {
        Text = "changed";
        return ++Count;
    }

    public int Look() => Count;
}

sealed class Words
{
    public string[] All = { "zero", "one" };
    public int At;
    public Counter Counter;
    public int? Start;

    public ReadOnlySpan<char> From(int n) => All[At].AsSpan(Math.Min(n, All[At].Length));

    public ReadOnlySpan<char> Next() => All[At++].AsSpan(At++);

    public ReadOnlySpan<char> Rest() => All[0].AsSpan(Start ?? 1);

    public ReadOnlySpan<char> Part(List<int> numbers) => All[0].AsSpan(numbers[0], numbers.Count);

    public ReadOnlySpan<char> After(string text) => All[0].AsSpan(int.Parse(text) + Counter.Look());

    public int Replace()
    {
        All[0] = "changed";
        return 1;
    }
}

static class Program
{
    private static void Print(ReadOnlySpan<char> span) => Console.WriteLine($"<{span.ToString()}>");

    private static int Swap(ref string a, ref string b)
    {
        (a, b) = (b, a);
        return 1;
    }

    static int Main()
    {
        var words = new Words();
        Print(words.From(9));
        Print(words.From(2));
        Print(words.Next());
        words.At = 0;
        Print(words.Rest());
        words.Start = 2;
        Print(words.Rest());
        Print(words.After("3"));
        var numbers = new List<int>();
        numbers.Add(2);
        Print(words.Part(numbers));

        // Each of these bounds changes the string, and the span shows the old one.
        words.Counter.Text = "before";
        if (words.Counter.Text != null)
        {
            Print(words.Counter.Text.AsSpan(words.Counter.Next()));
        }

        Print(words.All[0].AsSpan(words.Replace()));
        Print(words.All[0]);
        string a = "aaa";
        string b = "bbb";
        Print(a.AsSpan(Swap(ref a, ref b)));
        Print(a);
        string[] array = { "x1", "y2" };
        Print(array[0].AsSpan(Swap(ref array[0], ref a)));
        Print(array[0]);

        int i = 0;
        Print(array[i++].AsSpan(i++));
        Print(array[i - 1].AsSpan(i = 0));
        Console.WriteLine(i);
        return 0;
    }
}

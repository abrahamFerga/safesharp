using System;
using System.Collections.Generic;
using SafeSharp;

sealed class Document
{
    private readonly int[] _lines;

    public Document(int[] lines, string title)
    {
        _lines = lines;
        Title = title;
    }

    public string Title { get; }

    public ReadOnlySpan<int> Lines => _lines;

    public ReadOnlySpan<int> From(int start) => _lines.AsSpan(Math.Min(start, _lines.Length));

    public ReadOnlySpan<char> Start(int length) => Title.AsSpan(0, Math.Min(length, Title.Length));
}

sealed class Page
{
    private Shared<Document> _document;

    public Page(Shared<Document> document) { _document = document; }

    public ReadOnlySpan<int> Rest() => _document.Value.From(1);

    public int Next()
    {
        _document = new Shared<Document>(new Document(new int[] { 0 }, "next"));
        return 1;
    }

    // C# has loaded the old title before the page gets the next document.
    public void PrintTitle() => Program.Print(_document.Value.Title.AsSpan(Next()));
}

struct Fill : IChange<int[]>
{
    public int Value;
    public int Sum;

    public void Change(ref int[] numbers)
    {
        Span<int> span = numbers;
        span.Slice(1).Fill(Value);
        Spans.Split(span, 1, out var first, out var rest);
        first[0] = rest[0] + 1;
        foreach (int number in span)
        {
            Sum += number;
        }

        numbers = new int[] { Value, Sum };
        span = numbers;
        span[0]++;
        Sum += span[0];
    }
}

static class Program
{
    public static void Print(ReadOnlySpan<char> span) => Console.WriteLine($"<{span.ToString()}>");

    private static void Print(ReadOnlySpan<int> span)
    {
        Console.Write($"[{span.Length}]");
        foreach (int x in span)
        {
            Console.Write($" {x}");
        }

        Console.WriteLine();
    }

    private static int Number(int n)
    {
        Console.Write($"{n}: ");
        return n;
    }

    private static ReadOnlySpan<int> Part(in Shared<int[]> numbers, int start) => numbers.Value.AsSpan(start);

    private static Shared<int[]> Make(int n) => new Shared<int[]>(new int[] { n, n + 1 });

    static int Main()
    {
        // Every owner reads the same elements.
        var numbers = new Shared<int[]>(new int[] { 1, 2, 3 });
        ReadOnlySpan<int> span = numbers.Value;
        var other = numbers;
        Print(span.Slice(1));
        Print(other.Value.AsSpan(Number(1), Number(1)));
        Print(Part(in other, 2));
        numbers = Make(5);
        Print(other.Value);
        Print(Number(2) == 2 ? numbers.Value : other.Value);
        int[] copy = numbers.Value.AsSpan().ToArray();
        copy[0] = 9;
        Print(copy);
        Print(numbers.Value);
        Console.WriteLine(other.Value.AsSpan().IndexOf(3));

        // The temporary owner lives as long as the span needs it.
        Print(Make(7).Value.AsSpan(1));
        ReadOnlySpan<int> kept = Make(8).Value;
        Print(kept);

        var text = new Shared<string>("text" + Number(3));
        Print(text.Value.AsSpan(Math.Min(2, text.Value.Length)));
        Print(text.Value);

        var document = new Shared<Document>(new Document(new int[] { 10, 20, 30 }, "title"));
        var page = new Page(document);
        Print(page.Rest());
        Print(document.Value.Lines);
        Print(document.Value.Start(3));
        page.PrintTitle();
        page.PrintTitle();
        Print(document.Value.Title);

        var list = new List<Shared<int[]>>();
        list.Add(other);
        list.Add(Make(4));
        foreach (var item in list)
        {
            Print(item.Value.AsSpan(1));
        }

        Shared<int[]>? found = list[1];
        if (found != null)
        {
            Print(found.Value);
        }

        var pairs = new (int, Shared<string>?)[2];
        Span<(int, Shared<string>?)> parts = pairs;
        parts[0] = (1, text);
        parts[1] = parts[0];
        parts.Slice(0, 1).Clear();
        Shared<string>? second = pairs[1].Item2;
        if (second != null)
        {
            Print(second.Value);
        }

        // Only a lock lends its content for a change.
        var locked = new Shared<Locked<int[]>>(new Locked<int[]>(new int[] { 1, 2, 3 }));
        var again = locked;
        var fill = new Fill { Value = 7 };
        locked.Value.Change(ref fill);
        Console.WriteLine(fill.Sum);
        again.Value.Change(ref fill);
        Console.WriteLine(fill.Sum);
        return 0;
    }
}

using System;
using System.Collections.Generic;
using SafeSharp;

// Spans in iterators, and in the bodies of loops over sequences, where they can be bound again in every round (ADR-0050, ADR-0053).
internal sealed class Windows
{
    private readonly int[] _numbers = new int[] { 1, 2, 3, 4 };
    private int _start = -1;
    public ReadOnlySpan<int> Current => _numbers.AsSpan(_start, 2);
    public bool MoveNext() => ++_start < 3;
}

internal sealed class Numbers
{
    private readonly int[] _all = new int[] { 1, 2, 3, 4 };
    private readonly int _count = 3;
    private ReadOnlySpan<int> Used => _all.AsSpan(0, _count);
    public Windows GetEnumerator() => new Windows();

    public IEnumerable<int> Values()
    {
        for (int i = 0; i < Used.Length; i++)
        {
            yield return Used[i];
        }
    }

    public IEnumerable<int> Growing(int rounds)
    {
        for (int i = 0; i < rounds; i++)
        {
            foreach (ref int number in _all.AsSpan())
            {
                number += number;
            }

            yield return Used[1];
        }
    }
}

internal static class Program
{
    private static IEnumerable<int> Up(int count)
    {
        for (int i = 0; i < count; i++)
        {
            yield return i;
        }
    }

    private static IEnumerable<T> Same<T>(IEnumerable<T> items)
    {
        foreach (var item in items)
        {
            yield return item;
        }
    }

    private static IEnumerable<int[]> Arrays()
    {
        for (int i = 1; i < 4; i++)
        {
            yield return new int[] { i * 3, i * 2, i };
        }
    }

    // C# keeps no span across a 'yield return', so each one ends before.
    private static IEnumerable<int> Sums(int[] numbers, int size)
    {
        for (int start = 0; start + size <= numbers.Length; start += size)
        {
            int sum = 0;
            {
                ReadOnlySpan<int> part = numbers.AsSpan(start, size);
                foreach (int number in part)
                {
                    sum += number;
                }
            }

            yield return sum;
        }
    }

    private static IEnumerable<string> Words(string text)
    {
        int start = 0;
        for (int i = 0; i <= text.Length; i++)
        {
            if (i == text.Length || text[i] == ' ')
            {
                yield return text.AsSpan(start, i - start).ToString();
                start = i + 1;
            }
        }
    }

    private static void Print(string name, ReadOnlySpan<int> numbers)
    {
        Console.Write(name);
        foreach (int number in numbers)
        {
            Console.Write($" {number}");
        }

        Console.WriteLine();
    }

    private static ReadOnlySpan<int> From(in int[] numbers, int first)
    {
        foreach (int i in Up(numbers.Length))
        {
            if (numbers[i] == first)
            {
                return numbers.AsSpan(i);
            }
        }

        return default;
    }

    private static Span<int> Without(Span<int> numbers, int count)
    {
        foreach (int i in Up(count))
        {
            numbers = numbers.Slice(1);
            if (numbers.Length == 1)
            {
                return numbers;
            }
        }

        return numbers;
    }

    private static int Main()
    {
        var numbers = new int[] { 4, 2, 9, 1, 5, 6 };
        ReadOnlySpan<int> all = numbers;
        foreach (int sum in Same(Sums(numbers, all.Length / 3)))
        {
            Console.WriteLine($"sum {sum} {all[sum % all.Length]}");
        }

        foreach (string word in Words("spans of text"))
        {
            ReadOnlySpan<char> end = word.AsSpan(1);
            Console.WriteLine($"{end.ToString()} {end.Length}");
        }

        // The elements of a sequence, for one round.
        foreach (int[] array in Same(Arrays()))
        {
            ReadOnlySpan<int> end = array.AsSpan(1);
            foreach (int i in Up(end.Length))
            {
                Console.WriteLine(end[i]);
            }
        }

        // One span for all rounds, with changes through it.
        Span<int> rest = numbers;
        foreach (int i in Up(4))
        {
            rest[0] += 10 * i;
            if (i == 3)
            {
                break;
            }

            rest = rest.Slice(1);
        }

        Print("rest", rest);
        Print("numbers", numbers);

        // The spans and arrays of one round.
        foreach (int i in Up(3))
        {
            var own = new int[] { i, 7, 3, i + 4 };
            Span<int> part = own.AsSpan(1);
            part.Sort();
            Print("sorted", part);
            Span<int> three = stackalloc int[3];
            three[i] = i + 1;
            three.Sort((a, b) => b - a);
            Spans.Split(three, 1, out var first, out var others);
            if (first[0] == 2)
            {
                continue;
            }

            others[1] = first[0];
            Print("three", three);
        }

        Print("from", From(in numbers, 31));
        Print("from", From(in numbers, 100));
        Without(numbers, 2)[0] = 0;
        Without(numbers, 20)[0] = 0;
        Print("numbers", numbers);

        var pairs = new (int, int)[] { (1, 2), (3, 4) };
        foreach (int factor in Up(2))
        {
            foreach (var (a, b) in pairs.AsSpan())
            {
                Console.WriteLine(factor * a + b);
            }
        }

        var source = new Numbers();
        foreach (int value in source.Values())
        {
            Console.WriteLine(value);
        }

        foreach (int value in source.Growing(2))
        {
            Console.WriteLine(value);
        }

        var windows = source.GetEnumerator();
        while (windows.MoveNext())
        {
            Print("window", windows.Current);
        }

        return 0;
    }
}

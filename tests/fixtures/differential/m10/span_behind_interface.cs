using System;
using SafeSharp;

interface ISource
{
    [System.Diagnostics.Contracts.Pure]
    ReadOnlySpan<int> Read();

    Span<int> Change();

    [System.Diagnostics.Contracts.Pure]
    ReadOnlySpan<int> Longer(ReadOnlySpan<int> other);

    [System.Diagnostics.Contracts.Pure]
    int Sum(ReadOnlySpan<int> numbers, scoped Span<int> target);
}

sealed class Numbers : ISource
{
    private int[] _numbers = { 1, 2 };

    public ReadOnlySpan<int> Read() => _numbers;

    public Span<int> Change() => _numbers;

    public ReadOnlySpan<int> Longer(ReadOnlySpan<int> other) => other.Length > _numbers.Length ? other : _numbers;

    public int Sum(ReadOnlySpan<int> numbers, scoped Span<int> target)
    {
        target[0] = numbers[0];
        return numbers[0] + _numbers[0];
    }
}

sealed class Constant : ISource
{
    public ReadOnlySpan<int> Read() => [7, 8, 9];

    public Span<int> Change() => default;

    public ReadOnlySpan<int> Longer(ReadOnlySpan<int> other) => other;

    public int Sum(ReadOnlySpan<int> numbers, scoped Span<int> target) => target[0] = numbers.Length;
}

static class Program
{
    private static void Print(ReadOnlySpan<int> span)
    {
        Console.Write($"[{span.Length}]");
        foreach (int x in span)
        {
            Console.Write($" {x}");
        }

        Console.WriteLine();
    }

    private static void Use(ISource source)
    {
        int[] numbers = { 4, 5, 6 };
        Print(source.Read());
        source.Change().Fill(3);
        Print(source.Read());
        Print(source.Longer(numbers));
        Print(source.Longer(numbers.AsSpan(2)));
        int[] target = new int[1];
        Console.WriteLine(source.Sum(numbers, target) + target[0]);
    }

    static int Main()
    {
        Use(new Numbers());
        Use(new Constant());
        var shared = new Shared<ISource>(new Constant());
        Print(shared.Value.Read().Slice(1));
        return 0;
    }
}

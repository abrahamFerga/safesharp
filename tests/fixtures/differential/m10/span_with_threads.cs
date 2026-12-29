using System;
using SafeSharp;

sealed class Sum : IJob
{
    private readonly Shared<int[]> _numbers;
    private readonly Shared<Channel<int[]>> _results;
    private readonly int _from;

    public Sum(Shared<int[]> numbers, Shared<Channel<int[]>> results, int from)
    {
        _numbers = numbers;
        _results = results;
        _from = from;
    }

    public void Run()
    {
        int sum = 0;
        foreach (int number in _numbers.Value.AsSpan(_from, 50))
        {
            sum += number;
        }

        int[] result = new int[2];
        Span<int> span = result;
        span[0] = _from / 50;
        span[1] = sum;
        _results.Value.Send(result);
    }
}

sealed class Work
{
    public Shared<int[]> Numbers;
    public Locked<int[]> Sums = new Locked<int[]>(new int[2]);

    public Work(Shared<int[]> numbers) { Numbers = numbers; }
}

struct Add : IChange<int[]>
{
    public int At;
    public int Value;

    public void Change(ref int[] sums) => sums.AsSpan(At)[0] += Value;
}

struct Copy : IChange<int[]>
{
    public int First;
    public int Second;

    public void Change(ref int[] sums)
    {
        ReadOnlySpan<int> span = sums;
        First = span[0];
        Second = span[1];
    }
}

struct Half : IWork<Work>
{
    public void Run(int thread, in Work work)
    {
        foreach (int number in work.Numbers.Value.AsSpan(thread * 50, 50))
        {
            var add = new Add { At = thread, Value = number };
            work.Sums.Change(ref add);
        }
    }
}

static class Program
{
    static int Main()
    {
        int[] all = new int[100];
        for (int i = 0; i < all.Length; i++)
        {
            all[i] = i;
        }

        var numbers = new Shared<int[]>(all);
        var results = new Shared<Channel<int[]>>(new Channel<int[]>(2));
        ReadOnlySpan<int> span = numbers.Value;
        using (var first = Threads.Start(new Sum(numbers, results, 0)))
        {
            using var second = Threads.Start(new Sum(numbers, results, 50));
            Console.WriteLine(span[99]); // The threads have shares of their own.
        }

        int[] sums = new int[2];
        Span<int> target = sums;
        results.Value.Complete();
        while (results.Value.Receive(out var result))
        {
            ReadOnlySpan<int> part = result;
            target[part[0]] = part[1];
        }

        Console.WriteLine($"{sums[0]} {sums[1]}");

        var work = new Work(numbers);
        var half = new Half();
        Threads.Run(2, in half, in work);
        var copy = new Copy();
        work.Sums.Change(ref copy);
        Console.WriteLine($"{copy.First} {copy.Second} {span.Length}");
        return 0;
    }
}

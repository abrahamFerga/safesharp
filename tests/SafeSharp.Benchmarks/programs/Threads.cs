using System;
using System.Collections.Generic;
using SafeSharp;

// Reads what to do and with how many threads. The work is the same for every number of threads.
internal sealed class Item
{
    public readonly int Number;
    public readonly int[] Data;

    public Item(int number)
    {
        Number = number;
        Data = new int[4];
        Data[number & 3] = number;
    }
}

internal sealed class Shared
{
    public readonly int Threads;
    public readonly int[] Numbers = new int[1_000_000];
    public readonly Locked<long> Total = new Locked<long>(0);
    public readonly Locked<Queue<Item>> Items = new Locked<Queue<Item>>(new Queue<Item>());
    public readonly Locked<int> Turn = new Locked<int>(0);

    public Shared(int threads)
    {
        Threads = threads;
        for (int i = 0; i < Numbers.Length; i++)
        {
            Numbers[i] = i;
        }
    }
}

internal struct Add : IChange<long>
{
    public long Amount;

    public void Change(ref long value)
    {
        value += Amount;
        Amount = value;
    }
}

internal struct Put : IChange<Queue<Item>>
{
    public int Number;

    public void Change(ref Queue<Item> value)
    {
        value.Enqueue(new Item(Number));
    }
}

internal struct Take : IAttempt<Queue<Item>>
{
    public long Sum;

    public bool CanChange(in Queue<Item> value) => value.Count > 0;

    public void Change(ref Queue<Item> value)
    {
        var item = value.Dequeue();
        Sum += item.Number + item.Data[item.Number & 3];
    }
}

internal struct Pass : IAttempt<int>
{
    public int Thread;
    public int Threads;

    public bool CanChange(in int value) => value % Threads == Thread;

    public void Change(ref int value)
    {
        value++;
    }
}

// Every number in a part of the array, 1,000 times in all.
internal struct Sum : IWork<Shared>
{
    public void Run(int thread, in Shared shared)
    {
        int size = shared.Numbers.Length / shared.Threads;
        long sum = 0;
        for (int round = 0; round < 1_000; round++)
        {
            for (int i = thread * size; i < (thread + 1) * size; i++)
            {
                sum += shared.Numbers[i] ^ round;
            }
        }

        var add = new Add { Amount = sum };
        shared.Total.Change(ref add);
    }
}

// Every thread wants the same lock, 8,000,000 times in all.
internal struct Lock : IWork<Shared>
{
    public void Run(int thread, in Shared shared)
    {
        for (int i = 0; i < 8_000_000 / shared.Threads; i++)
        {
            var add = new Add { Amount = 1 };
            shared.Total.Change(ref add);
        }
    }
}

// Every thread puts objects into a queue and takes others out of it, 2,000,000 in all.
internal struct Hand : IWork<Shared>
{
    public void Run(int thread, in Shared shared)
    {
        var take = new Take();
        for (int i = 0; i < 2_000_000 / shared.Threads; i++)
        {
            var put = new Put { Number = i };
            shared.Items.Change(ref put);
            shared.Items.WaitFor(ref take);
        }

        var add = new Add { Amount = take.Sum };
        shared.Total.Change(ref add);
    }
}

// The threads take turns, 200,000 in all.
internal struct Turns : IWork<Shared>
{
    public void Run(int thread, in Shared shared)
    {
        var pass = new Pass { Thread = thread, Threads = shared.Threads };
        for (int i = 0; i < 200_000 / shared.Threads; i++)
        {
            shared.Turn.WaitFor(ref pass);
        }

        var add = new Add { Amount = thread + 1 };
        shared.Total.Change(ref add);
    }
}

// Every thread builds lists of its own, with 20,000,000 objects and arrays in all.
internal struct Allocate : IWork<Shared>
{
    public void Run(int thread, in Shared shared)
    {
        long sum = 0;
        for (int round = 0; round < 1_600 / shared.Threads; round++)
        {
            var list = new List<Item>();
            for (int i = 0; i < 6_250; i++)
            {
                list.Add(new Item(i));
            }

            sum += list[round].Data[round & 3];
        }

        var add = new Add { Amount = sum > 0 ? 1 : 0 };
        shared.Total.Change(ref add);
    }
}

internal static class Program
{
    private static int Main()
    {
        string kind = Console.ReadLine() ?? "";
        int threads = 0;
        foreach (char digit in Console.ReadLine() ?? "")
        {
            threads = threads * 10 + (digit - '0');
        }

        if (threads < 1)
        {
            return 1;
        }

        var shared = new Shared(threads);
        switch (kind)
        {
            case "sum":
                var sum = new Sum();
                Threads.Run(threads, in sum, in shared);
                break;
            case "lock":
                var one = new Lock();
                Threads.Run(threads, in one, in shared);
                break;
            case "queue":
                var hand = new Hand();
                Threads.Run(threads, in hand, in shared);
                break;
            case "turns":
                var turns = new Turns();
                Threads.Run(threads, in turns, in shared);
                break;
            case "allocate":
                var allocate = new Allocate();
                Threads.Run(threads, in allocate, in shared);
                break;
            default:
                return 2;
        }

        var total = new Add();
        shared.Total.Change(ref total);
        Console.WriteLine(total.Amount);
        return 42;
    }
}

using System;
using System.Collections.Generic;
using SafeSharp;

/// <summary>Three producers and two consumers with little room between them. The order varies, and the sums do not.</summary>
static class Program
{
    static int Main()
    {
        var orders = new Shared<Channel<Order>>(new Channel<Order>(2));
        var results = new Shared<Channel<string>>(new Channel<string>(1));
        var open = new Shared<AtomicLong>(new AtomicLong(3));
        var consumers = new Shared<AtomicLong>(new AtomicLong(2));
        using var a = Threads.Start(new Producer(orders, open, 1));
        using var b = Threads.Start(new Producer(orders, open, 2));
        using var c = Threads.Start(new Producer(orders, open, 3));
        using var d = Threads.Start(new Consumer(orders, results, consumers));
        using var e = Threads.Start(new Consumer(orders, results, consumers));

        int count = 0;
        int sum = 0;
        while (results.Value.Receive(out var line))
        {
            count++;
            sum += line.Length;
        }

        Console.WriteLine($"{count} {sum}");
        return 0;
    }
}

sealed class Order
{
    public readonly List<string> Lines = new();
}

sealed class Producer : IJob
{
    private readonly Shared<Channel<Order>> _orders;
    private readonly Shared<AtomicLong> _open;
    private readonly int _number;

    public Producer(Shared<Channel<Order>> orders, Shared<AtomicLong> open, int number)
    {
        _orders = orders;
        _open = open;
        _number = number;
    }

    public void Run()
    {
        for (int i = 0; i < 100; i++)
        {
            var order = new Order();
            for (int line = 0; line < _number; line++)
            {
                order.Lines.Add($"line {line}");
            }

            _orders.Value.Send(order);
        }

        // The last one ends the channel.
        if (_open.Value.Add(-1) == 0)
        {
            _orders.Value.Complete();
        }
    }
}

sealed class Consumer : IJob
{
    private readonly Shared<Channel<Order>> _orders;
    private readonly Shared<Channel<string>> _results;
    private readonly Shared<AtomicLong> _open;

    public Consumer(Shared<Channel<Order>> orders, Shared<Channel<string>> results, Shared<AtomicLong> open)
    {
        _orders = orders;
        _results = results;
        _open = open;
    }

    public void Run()
    {
        while (_orders.Value.Receive(out var order))
        {
            foreach (string line in order.Lines)
            {
                _results.Value.Send(line);
            }
        }

        if (_open.Value.Add(-1) == 0)
        {
            _results.Value.Complete();
        }
    }
}

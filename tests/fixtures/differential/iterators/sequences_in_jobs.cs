using System;
using System.Collections.Generic;
using SafeSharp;

sealed class Order { public readonly int Number; public Order(int number) { Number = number; } }

struct Add : IChange<int>
{
    private readonly int _n;
    public Add(int n) { _n = n; }
    public void Change(ref int value) { value += _n; }
}

struct Get : IChange<int>
{
    public int Value;
    public void Change(ref int value) { Value = value; }
}

sealed class Numbers
{
    private readonly int _end;
    public Numbers(int end) { _end = end; }
    public IEnumerable<int> Even() { for (int i = 0; i < _end; i += 2) yield return i; }
    public IEnumerator<int> GetEnumerator() { foreach (int i in Even()) yield return i + 1; }
}

sealed class Producer : IJob
{
    private readonly Shared<Channel<Order>> _orders;
    private readonly Shared<Locked<int>> _total;
    private readonly Numbers _numbers = new Numbers(40);
    public Producer(Shared<Channel<Order>> orders, Shared<Locked<int>> total) { _orders = orders; _total = total; }
    public void Run()
    {
        foreach (int n in Program.Every(_numbers.Even(), 3))
        {
            var add = new Add(n);
            _total.Value.Change(ref add);
            _orders.Value.Send(new Order(n));
        }

        foreach (int n in _numbers) _orders.Value.Send(new Order(n));
        _orders.Value.Complete();
    }
}

static class Program
{
    public static IEnumerable<int> Every(IEnumerable<int> s, int k) { int i = 0; foreach (int x in s) if (i++ % k == 0) yield return x; }

    // The channel gives its objects away, and the iterator lends each of them.
    static IEnumerable<Order> Received(Shared<Channel<Order>> orders)
    {
        while (orders.Value.Receive(out var order)) yield return order;
        Console.WriteLine("complete");
    }

    static int Main()
    {
        var orders = new Shared<Channel<Order>>(new Channel<Order>(2));
        var total = new Shared<Locked<int>>(new Locked<int>(0));
        int count = 0, sum = 0;
        using var job = Threads.Start(new Producer(orders, total));
        foreach (var order in Received(orders)) { count++; sum += order.Number; }
        foreach (int n in Every(new Numbers(9).Even(), 2)) { var add = new Add(n); total.Value.Change(ref add); if (n > 5) break; }
        var get = new Get();
        total.Value.Change(ref get);
        Console.WriteLine($"{count} {sum} {get.Value}");
        return 0;
    }
}

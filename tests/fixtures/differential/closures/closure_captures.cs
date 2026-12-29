using System;
using System.Collections.Generic;

sealed class Box
{
    public int Value;

    public Box(int value)
    {
        Value = value;
    }
}

struct Pair
{
    public Box? First;
    public int Count;
}

sealed class Counter
{
    private int _count;
    private int _step = 2;

    public int Count => _count;

    // 'this' is captured, once before and once after another variable.
    public void Run(int times)
    {
        int done = 0;
        Repeat(() => { _count += _step; done++; }, times);
        Repeat(() => { done++; _count += done; }, times);
        Func<int> read = () => done + _count;
        Console.WriteLine(read() + _step);
    }

    private static void Repeat(Action action, int times)
    {
        for (int i = 0; i < times; i++)
        {
            action();
        }
    }
}

static class Program
{
    static int Step(ref int log, int value)
    {
        log = log * 10 + value;
        return value;
    }

    static void Main()
    {
        // Both sides see each other's changes.
        int sum = 0;
        Action<int> add = x => sum += x;
        for (int i = 1; i < 5; i++)
        {
            add(i);
        }

        Console.WriteLine(sum);
        sum = 100;
        Action<int> again = x => sum += x;
        again(1);
        Console.WriteLine(sum);
        var counter = new Counter();
        counter.Run(3);
        Console.WriteLine(counter.Count);

        // Each turn has its own variable; a 'for' has one for all turns.
        int total = 0;
        for (int i = 0; i < 4; i++)
        {
            int fresh = i * i;
            Action step = () => { fresh++; total += fresh; };
            step();
            step();
        }

        Console.WriteLine(total);
        for (int i = 0; i < 10; i++)
        {
            Action skip = () => i += 2;
            skip();
            Console.WriteLine(i);
        }

        foreach (int number in new int[] { 4, 5, 6 })
        {
            Func<int> twice = () => number * 2;
            if (number == 5)
            {
                continue;
            }

            Console.WriteLine(twice());
        }

        // Nested lambdas change a variable that is two levels out.
        int deep = 0;
        Action outer = () =>
        {
            Action middle = () =>
            {
                Action inner = () => deep++;
                inner();
                inner();
                deep *= 3;
            };
            middle();
            middle();
        };
        outer();
        Console.WriteLine(deep);

        // Objects, replaced through the lambda and changed in place.
        Box? held = new Box(1);
        Func<int, Box?> swap = n =>
        {
            var old = held;
            held = new Box(n);
            return old;
        };
        var first = swap(2);
        var second = swap(3);
        Console.WriteLine($"{(first == null ? 0 : first.Value)} {(second == null ? 0 : second.Value)} {(held == null ? 0 : held.Value)}");
        var list = new List<Box> { new Box(10), new Box(20) };
        foreach (var box in list)
        {
            Action grow = () => box.Value++;
            grow();
            Console.WriteLine(box.Value);
        }

        var lent = list[0];
        Action set = () => lent.Value = 50;
        set();
        Console.WriteLine(list[0].Value);
        Action<Box> keep = b => list.Add(b);
        keep(new Box(30));
        Console.WriteLine(list.Count);
        var pair = new Pair();
        pair.First = new Box(5);
        Action change = () => { pair.Count++; pair.First = new Box(pair.Count + 7); };
        change();
        change();
        Console.WriteLine($"{pair.Count} {(pair.First == null ? 0 : pair.First.Value)}");
        string? text = null;
        Action fill = () => text = $"text {pair.Count}";
        fill();
        Console.WriteLine(text ?? "none");

        // Order of evaluation, with a call of the delegate in its own argument.
        int log = 0;
        Func<int, int, int> order = (x, y) => Step(ref log, 9) + x - y;
        Console.WriteLine(order(4, order(1, 2)));
        Console.WriteLine(log);
    }
}

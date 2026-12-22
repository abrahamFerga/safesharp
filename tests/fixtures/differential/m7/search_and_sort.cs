using System;
using System.Collections.Generic;

enum Level : sbyte
{
    Low = -5,
    Middle = 0,
    High = 5,
}

struct Reading
{
    public double Value;
    public Level Level;
}

struct Nested
{
    public Reading Reading;
    public float Scale;
}

static class Program
{
    static double Zero() => 0;

    static void Show(in List<int> list)
    {
        foreach (int item in list)
        {
            Console.Write($"{item} ");
        }

        Console.WriteLine($"{list.Count} {list.Capacity}");
    }

    static void Main()
    {
        var list = new List<int> { 5, 3, 9, 3, -4, int.MaxValue, int.MinValue, 0 };
        Console.WriteLine($"{list.IndexOf(3)} {list.LastIndexOf(3)} {list.IndexOf(4)} {list.LastIndexOf(4)} {list.Contains(9)} {list.Contains(8)}");
        Console.WriteLine($"{list.Remove(3)} {list.Remove(77)} {list.IndexOf(3)}");
        list.Sort();
        Show(in list);
        list.Clear();
        list.Sort();
        Console.WriteLine($"{list.IndexOf(0)} {list.LastIndexOf(0)} {list.Remove(0)}");
        for (int i = 0; i < 100; i++)
        {
            list.Add(i * 7919 % 101 - 50);
        }

        list.Sort();
        Show(in list);

        // NaN is equal to itself here, although the operator says otherwise. Both zeros are equal.
        double nan = Zero() / Zero();
        var numbers = new List<double> { 1.5, -Zero(), nan };
        Console.WriteLine($"{numbers.IndexOf(0)} {numbers.IndexOf(nan)} {numbers.Contains(2)}");
        var readings = new Stack<Reading>();
        readings.Push(new Reading { Value = nan, Level = Level.High });
        readings.Push(new Reading { Value = 0 });
        Console.WriteLine($"{readings.Contains(new Reading { Value = nan, Level = Level.High })} {readings.Contains(new Reading { Value = nan })} {readings.Contains(new Reading { Value = -Zero() })}");
        var nested = new Queue<Nested>();
        nested.Enqueue(new Nested { Reading = new Reading { Value = -Zero() }, Scale = (float)nan });
        Console.WriteLine($"{nested.Contains(new Nested { Scale = (float)nan })} {nested.Contains(default)}");

        var levels = new List<Level> { Level.High, Level.Low, Level.Middle };
        levels.Sort();
        var bytes = new List<byte> { 200, 100, 0 };
        bytes.Sort();
        var large = new List<ulong> { ulong.MaxValue, 1, 1UL << 63 };
        large.Sort();
        var text = new List<char> { 'z', 'A', 'm' };
        text.Sort();
        var flags = new List<bool> { true, false, true };
        flags.Sort();
        Console.WriteLine($"{(int)levels[0]} {(int)levels[2]} {bytes[0]} {bytes[2]} {large[1]} {text[0]}{text[1]}{text[2]} {flags[0]} {flags[1]}");
    }
}

using System;

struct Cell { public int Value; }

sealed class Log
{
    private int _count;
    public int Extra { get; set; }
    public int Next(int value) { _count++; Console.Write($"{_count}:{value} "); return value; }
    public int this[int index]
    {
        get { Console.Write($"get{index} "); return Extra; }
        set { Console.Write($"set{index}={value} "); Extra = value; }
    }
}

static class Program
{
    static int Trace(string name, int value) { Console.Write($"{name} "); return value; }
    static bool Check(string name, bool value) { Console.Write($"{name} "); return value; }
    static int Three(int a, int b, int c) => a * 100 + b * 10 + c;
    static void Line() => Console.WriteLine();

    static int Main()
    {
        int x = 1;
        Console.WriteLine(x++ + x++ * x++);
        Console.WriteLine(++x - x-- + x);
        x = 5;
        x += x++ + ++x;
        Console.WriteLine(x);
        Console.WriteLine(Three(c: Trace("c", 3), a: Trace("a", 1), b: Trace("b", 2)));

        var a = new int[4];
        int i = 0;
        a[i++] = i;
        a[i++] += i * 10;
        a[i] = i++;
        a[i] = a[i - 1] = i;
        foreach (int v in a) Console.Write($"{v} ");
        Line();

        a[Trace("index", 1)] += Trace("value", 5);
        a[Trace("index", 2)]++;
        Console.WriteLine($"{a[1]} {a[2]}");

        var log = new Log();
        log[log.Next(7)] = log.Next(8);
        Line();
        log[log.Next(1)] += log.Next(2);
        Line();
        Console.WriteLine(log[log.Next(3)]++);
        Console.WriteLine(--log[0]);
        log.Extra *= log.Next(3) + log.Extra;
        Console.WriteLine(log.Extra);

        bool result = Check("a", false) && Check("b", true) || Check("c", true) && !Check("d", false);
        Console.WriteLine(result);
        result = Check("a", true) | Check("b", true) & Check("c", false) ^ Check("d", true);
        Console.WriteLine(result);
        result &= Check("e", false);
        Console.WriteLine(result);
        Console.WriteLine(Check("condition", true) ? Trace("first", 1) : Trace("second", 2));

        var cells = new Cell[2];
        int k = 0;
        cells[k].Value = ++k;
        cells[k].Value = cells[k - 1].Value + ++k;
        Console.WriteLine($"{cells[0].Value} {cells[1].Value}");
        return 0;
    }
}

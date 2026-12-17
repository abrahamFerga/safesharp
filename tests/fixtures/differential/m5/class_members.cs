using System;

sealed class Counter
{
    public const int Step = 5;
    private static int Twice(int x) => x * 2;

    private int _value = Trace("field", Twice(4));
    public int Limit { get; init; } = Trace("property", 100);
    public string Name { get; private set; } = "none";
    public readonly int Start;

    public Counter() { Trace("constructor", 0); }
    public Counter(int start, string name) { Trace("constructor", start); _value = start; Start = start; Name = name; }

    public int Value
    {
        get => _value;
        set
        {
            if (value > Limit) { _value = Limit; return; }
            _value = value;
        }
    }

    public bool IsFull => Value == Limit;
    public Counter Renamed(string name) => new(_value, name) { Limit = Limit };
    public void Increase() => Increase(Step);
    public void Increase(int by) { Value += by; }
    private static int Trace(string what, int value) { Console.Write($"[{what} {value}]"); return value; }
}

static class Program
{
    static void Show(in Counter c) => Console.WriteLine($" {c.Name}: {c.Value} of {c.Limit} from {c.Start} {c.IsFull}");

    static int Main()
    {
        var a = new Counter();
        Show(in a);
        var b = new Counter(90, "second") { Limit = 99 };
        Show(in b);
        b.Increase();
        Show(in b);
        b.Increase(50);
        Show(in b);
        b.Value -= 9;
        Show(in b);
        var c = b.Renamed("third");
        Show(in c);
        Console.WriteLine(Counter.Step + a.Value);
        return 0;
    }
}

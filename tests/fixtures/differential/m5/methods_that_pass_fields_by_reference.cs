using System;

struct Counter
{
    public int Value;
    public int Steps;
    private static int Add(ref int target, int amount) { target += amount; return target; }
    private static void Set(out int target) { target = 5; }
    public int Step(int amount) => Add(ref Value, amount) + Add(ref Steps, 1);
    public void Reset() { Set(out Value); }
    public int Indirect() => Step(2);
    public int ThroughLocal() { ref int value = ref Value; value++; return value; }
}

sealed class Holder
{
    public Counter Counter;
    public readonly Counter Fixed;
    private int[] _items = new int[3];
    private static void Fill(ref int[] items) { for (int i = 0; i < items.Length; i++) items[i] += i + 1; }
    private static void Increment(ref int item) { item++; }
    public int Run() { Fill(ref _items); Increment(ref _items[1]); return _items[0] * 100 + _items[1] * 10 + _items[2]; }
    public int RunCounter() => Counter.Step(3) + Counter.Indirect();
}

static class Program
{
    static int CopyOf(in Counter counter) => counter.Step(10) + counter.Value;

    static int Main()
    {
        var counter = new Counter();
        Console.Write($"{counter.Step(4)} {counter.Indirect()} {counter.ThroughLocal()} {counter.Value} {counter.Steps} ");
        counter.Reset();
        Console.Write($"{CopyOf(in counter)} {counter.Value} ");
        var holder = new Holder();
        Console.Write($"{holder.Run()} {holder.Run()} {holder.RunCounter()} {holder.Counter.Value} ");
        Console.WriteLine($"{holder.Fixed.Step(9)} {holder.Fixed.ThroughLocal()} {holder.Fixed.Value}");
        return 0;
    }
}

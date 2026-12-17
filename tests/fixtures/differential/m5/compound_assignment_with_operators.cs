using System;

struct Step
{
    public int By;
    public Step(int by) { By = by; }
    public static int operator +(long a, Step b) { return (int)(a >> 1) + b.By; }
    public static short operator -(int a, Step b) { return (short)(a - b.By); }
    public static float operator *(double a, Step b) { return (float)(a / 3 * b.By); }
    public static char operator ^(ushort a, Step b) { return (char)(a + b.By); }
    public static Step operator /(Step a, int b) { return new Step(a.By / b); }
    public static Step operator /(Step a, byte b) { return new Step(a.By - b); }
}

sealed class Holder
{
    private int _number = 40;
    public int Reads;
    public int Number { get { Reads++; return _number; } set { _number = value * 2; } }
    public long this[int i] { get => _number + i; set => _number = (int)value - i; }
}

static class Program
{
    static int Main()
    {
        int i = 100;
        i += new Step(3);
        long l = 5_000_000_000;
        l += new Step(4);
        short s = 10;
        s -= new Step(20);
        int wide = 70000;
        wide -= new Step(1);
        double d = 10;
        d *= new Step(7);
        float f = 1.1f;
        f *= new Step(2);
        char c = 'a';
        c ^= new Step(2);
        var step = new Step(90);
        step /= 4;
        byte small = 5;
        step /= small;
        var holder = new Holder();
        holder.Number += new Step(1);
        holder[3] += new Step(2);
        var items = new long[2];
        items[1] = 9;
        items[1] += new Step(3);
        Console.WriteLine($"{i} {l} {s} {wide} {(long)(d * 1000)} {(long)(f * 1000)} {c} {step.By} {holder.Number} {holder.Reads} {items[1]}");
        return i;
    }
}

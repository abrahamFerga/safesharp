using System;

struct Flag
{
    public int Value;
    public Flag(int value) { Value = value; }
    public static bool operator !(Flag a) { Console.Write($"not{a.Value} "); return a.Value == 0; }
    public static bool operator ==(Flag a, bool b) { Console.Write($"eq{a.Value}{b} "); return (a.Value != 0) == b; }
    public static bool operator !=(Flag a, bool b) { Console.Write($"ne{a.Value}{b} "); return (a.Value != 0) != b; }
    public static bool operator ==(bool a, Flag b) { Console.Write($"left{a}{b.Value} "); return (b.Value != 0) == a; }
    public static bool operator !=(bool a, Flag b) => !(a == b);
}

static class Program
{
    static int Main()
    {
        var on = new Flag(1);
        var off = new Flag(0);
        int result = 0;
        if (!on) result += 1; else result += 2;
        if (!off) result += 4;
        if (on == true) result += 8;
        if (on == false) result += 16;
        if (off != true) result += 32;
        if (true == on) result += 64;
        if (false != off) result += 128;
        if (!off && on == true || !on) result += 256;
        if (!(on == true)) result += 512;
        if ((!off) == true) result += 1024;
        while (!off) { off = new Flag(result); }
        bool x = !on ? on == true : !(off == true);
        Console.WriteLine(x);
        Console.WriteLine(result);
        return result & 127;
    }
}

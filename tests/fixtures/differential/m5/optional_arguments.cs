using System;

enum Mode { Slow = 3, Fast }

static class Program
{
    const int Base = 7;

    static int F(int a, int b = Base * 2, long c = -1, bool d = true, char e = 'x', string f = "text", double g = 0.5, Mode h = Mode.Fast)
    {
        Console.WriteLine($"{a} {b} {c} {d} {e} {f} {(int)(g * 10)} {(int)h}");
        return a;
    }

    static int Main()
    {
        F(1);
        F(1, 2);
        F(1, c: 3);
        F(1, f: "other", d: false, e: 'y');
        F(h: Mode.Slow, a: 9, g: 2);
        return F(a: 5, b: 6, 7);
    }
}

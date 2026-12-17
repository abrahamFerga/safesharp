using System;

static class Program
{
    static void Compare(double a, double b) => Console.WriteLine($"{a < b} {a <= b} {a > b} {a >= b} {a == b} {a != b}");

    static void CompareSingle(float a, float b) => Console.WriteLine($"{a < b} {a <= b} {a > b} {a >= b} {a == b} {a != b}");

    static bool IsNaN(double value) => value != value;

    static long Scaled(double value) => (long)(value * 1000000);

    static int Main()
    {
        double nan = 0.0 / 0.0, infinity = 1.0 / 0.0;
        Compare(nan, nan);
        Compare(nan, 1);
        Compare(infinity, infinity);
        Compare(-infinity, infinity);
        Compare(0.0, -0.0);
        CompareSingle(0f / 0f, 1);
        CompareSingle(0.1f, 0.1f);
        Console.WriteLine(0.1f == 0.1);
        Console.WriteLine(0.1 + 0.2 == 0.3);
        Console.WriteLine(1 / -0.0 == -infinity);
        double zero = 0;
        Console.WriteLine(1 / -zero == -infinity);
        Console.WriteLine(1 / (zero * -1) < 0);
        Console.WriteLine(Scaled(7.5 % 2));
        Console.WriteLine(Scaled(-7.5 % 2));
        Console.WriteLine(Scaled(7.5 % -2));
        Console.WriteLine(IsNaN(5 % zero));
        Console.WriteLine(Scaled(5 % infinity));
        Console.WriteLine(IsNaN(infinity - infinity));
        Console.WriteLine(Scaled(Math.Sqrt(2)));
        Console.WriteLine(IsNaN(Math.Sqrt(-1)));
        float f = 16777216;
        f++;
        Console.WriteLine((int)f);
        double d = 16777216;
        d++;
        Console.WriteLine((int)d);
        f = 0;
        d = 0;
        for (int i = 0; i < 10; i++) { f += 0.1f; d += 0.1; }
        Console.WriteLine($"{f == 1} {d == 1} {(long)(f * 100000000.0)} {(long)(d * 1e17)}");
        float third = 1f / 3;
        Console.WriteLine((long)(third * 1e10));
        Console.WriteLine((long)(third * 3f * 1e10f));
        bool inside = !(nan >= 0);
        Console.WriteLine(inside);
        Console.WriteLine(nan < 1 ? "less" : "not less");
        if (!(nan < 1)) Console.WriteLine("negated");
        return 0;
    }
}

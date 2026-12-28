using System;

static class Program
{
    static void Show(double value)
    {
        Console.WriteLine($"{value:F0} {value:F1} {value:F2} {value:F3} {value:F9} {value:F10} {value:F15} {value:F}");
    }

    static void Main()
    {
        // Exactly in the middle: to the even digit.
        Show(0.5);
        Show(1.5);
        Show(2.5);
        Show(-0.5);
        Show(0.25);
        Show(0.75);
        Show(0.125);
        Show(0.375);
        Show(4503599627370495.5);
        Show(0.00048828125);

        // Not in the middle, although the shortest text looks so.
        Show(1.005);
        Show(0.05);
        Show(0.15);
        Show(0.95);
        Show(9.995);
        Show(0.5000000000000001);

        // A digit more after rounding.
        Show(9.9999999999999);
        Show(99.96);
        Show(0.99);
        Show(-999.9999);
        Show(0.09999999999999999);

        Show(0);
        Show(-0.0);
        Show(-0.001);
        Show(double.NaN);
        Show(double.NegativeInfinity);
        Show(double.Epsilon);
        Show(double.MinValue);
        Show(1e22);
        Show(1e23);
        Show(9007199254740992);
        Show(18014398509481984);
        Show(1.0 / 3);
        Show(1e-10);
        Show(123456789.123456789);

        Console.WriteLine(double.Epsilon.ToString("F1074"));
        Console.WriteLine(2.2250738585072014E-308.ToString("f400"));
        Console.WriteLine(0.1.ToString("F60"));
        Console.WriteLine(0.1f.ToString("F30"));
        Console.WriteLine(16777216f.ToString("F01"));
        Console.WriteLine(float.MaxValue.ToString("F3"));
        Console.WriteLine($"{0.1f:F9}|{1e17:G}|{1e8f:R}|{(1.5 + 1):F1}");
        const string format = "F2";
        Console.WriteLine(2.345.ToString(format));
    }
}

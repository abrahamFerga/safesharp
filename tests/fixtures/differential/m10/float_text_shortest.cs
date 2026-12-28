using System;

static class Program
{
    static double Power(int exponent)
    {
        double value = 1;
        for (; exponent > 0; exponent--) { value *= 2; }
        for (; exponent < 0; exponent++) { value *= 0.5; }
        return value;
    }

    static double Zero() => 0;

    static void Main()
    {
        // The limits of the notation without an exponent.
        double ten = 1;
        double tenth = 1;
        float small = 1;
        for (int i = 0; i < 20; i++)
        {
            Console.WriteLine(ten);
            Console.WriteLine(-ten - 0.5);
            Console.WriteLine(tenth);
            Console.WriteLine(small);
            Console.WriteLine(small * 1.2345678f);
            ten *= 10;
            tenth /= 10;
            small *= 10;
        }

        Console.WriteLine(99999999999999984.0);
        Console.WriteLine(999999980f);
        Console.WriteLine(0.0001);
        Console.WriteLine(0.000099999999999999991);

        // No finite number, and both zeros.
        Console.WriteLine(Zero());
        Console.WriteLine(-Zero());
        Console.WriteLine((float)-Zero());
        Console.WriteLine(Zero() / Zero());
        Console.WriteLine(1 / Zero());
        Console.WriteLine(-1f / (float)Zero());

        // The smallest and largest numbers, and the borders of the subnormal ones.
        Console.WriteLine(double.Epsilon);
        Console.WriteLine(double.MaxValue);
        Console.WriteLine(double.MinValue);
        Console.WriteLine(2.2250738585072014E-308);
        Console.WriteLine(2.2250738585072009E-308);
        Console.WriteLine(4.4501477170144023E-308);
        Console.WriteLine(4.4501477170144028E-308);
        Console.WriteLine(float.Epsilon);
        Console.WriteLine(float.MaxValue);
        Console.WriteLine(1.17549435E-38f);
        Console.WriteLine(1.17549421E-38f);

        // Known hard cases: 17 digits, a tie between two candidates, and an interval that is smaller below than above.
        Console.WriteLine(9007199254740993.0);
        Console.WriteLine(5e-324 * 4);
        Console.WriteLine(2.98023223876953125E-8);
        Console.WriteLine(9.5367431640625E-07);
        Console.WriteLine(1.8014398509481984E16);
        Console.WriteLine(8.41E+21);
        Console.WriteLine(2.0919495182368195E+19);
        Console.WriteLine(4.35E-300 * 0.1);
        Console.WriteLine(0.1 + 0.2);
        Console.WriteLine(1 / 3.0);
        Console.WriteLine(2 / 3f);
        Console.WriteLine(5e-45f);
        Console.WriteLine(1.4757395E+20f);
        Console.WriteLine(8388608f);
        Console.WriteLine(33554432f);

        for (int i = -1074; i < 1024; i += 37)
        {
            double value = Power(i);
            Console.WriteLine(value);
            Console.WriteLine(-value * 1.9999999999999998);
            Console.WriteLine((float)value);
        }
    }
}

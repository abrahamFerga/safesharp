using System;

// Every function for every pair of interesting values. The output says exactly which double each result is.
sealed class Results
{
    private ulong _hash = 1469598103934665603;

    public void Mix(long value)
    {
        _hash = (_hash ^ (ulong)value) * 1099511628211;
    }

    public void Mix(double value)
    {
        if (value != value)
        {
            Mix(-1);
            return;
        }

        bool isNegative = value < 0 || (value == 0 && 1 / value < 0);
        Mix(isNegative ? 1L : 0L);
        value = isNegative ? -value : value;
        if (value == 0 || value > double.MaxValue)
        {
            Mix(value == 0 ? 2L : 3L);
            return;
        }

        int exponent = 0;
        while (value >= 9007199254740992)
        {
            value /= 2;
            exponent++;
        }

        while (value < 4503599627370496)
        {
            value *= 2;
            exponent--;
        }

        Mix(exponent);
        Mix((long)value);
    }

    public void Show(string name)
    {
        Console.WriteLine($"{name} {_hash}");
    }
}

static class Program
{
    static void Integers(ref Results results)
    {
        var values = new long[]
        {
            0, 1, -1, 2, -2, 99, 127, 128, -127, -128, -129, 255, 256, 32767, 32768, -32767, -32768, -32769, 65535, 65536,
            2147483647, 2147483648, -2147483647, -2147483648, -2147483649, 4294967295, 4294967296,
            9223372036854775807, -9223372036854775807, -9223372036854775807 - 1,
        };
        foreach (long a in values)
        {
            if ((sbyte)a != sbyte.MinValue) { results.Mix(Math.Abs((sbyte)a)); }
            if ((short)a != short.MinValue) { results.Mix(Math.Abs((short)a)); }
            if ((int)a != int.MinValue) { results.Mix(Math.Abs((int)a)); }
            if (a != long.MinValue) { results.Mix(Math.Abs(a)); }
            results.Mix(Math.Sign((sbyte)a));
            results.Mix(Math.Sign((short)a));
            results.Mix(Math.Sign((int)a));
            results.Mix(Math.Sign(a));
            foreach (long b in values)
            {
                results.Mix(Math.Min((sbyte)a, (sbyte)b));
                results.Mix(Math.Max((sbyte)a, (sbyte)b));
                results.Mix(Math.Min((byte)a, (byte)b));
                results.Mix(Math.Max((byte)a, (byte)b));
                results.Mix(Math.Min((short)a, (short)b));
                results.Mix(Math.Max((short)a, (short)b));
                results.Mix(Math.Min((ushort)a, (ushort)b));
                results.Mix(Math.Max((ushort)a, (ushort)b));
                results.Mix(Math.Min((int)a, (int)b));
                results.Mix(Math.Max((int)a, (int)b));
                results.Mix(Math.Min((uint)a, (uint)b));
                results.Mix(Math.Max((uint)a, (uint)b));
                results.Mix(Math.Min(a, b));
                results.Mix(Math.Max(a, b));
                results.Mix((long)Math.Min((ulong)a, (ulong)b));
                results.Mix((long)Math.Max((ulong)a, (ulong)b));
                foreach (long c in values)
                {
                    if ((sbyte)b <= (sbyte)c) { results.Mix(Math.Clamp((sbyte)a, (sbyte)b, (sbyte)c)); }
                    if ((byte)b <= (byte)c) { results.Mix(Math.Clamp((byte)a, (byte)b, (byte)c)); }
                    if ((short)b <= (short)c) { results.Mix(Math.Clamp((short)a, (short)b, (short)c)); }
                    if ((ushort)b <= (ushort)c) { results.Mix(Math.Clamp((ushort)a, (ushort)b, (ushort)c)); }
                    if ((int)b <= (int)c) { results.Mix(Math.Clamp((int)a, (int)b, (int)c)); }
                    if ((uint)b <= (uint)c) { results.Mix(Math.Clamp((uint)a, (uint)b, (uint)c)); }
                    if (b <= c) { results.Mix(Math.Clamp(a, b, c)); }
                    if ((ulong)b <= (ulong)c) { results.Mix((long)Math.Clamp((ulong)a, (ulong)b, (ulong)c)); }
                }
            }
        }

        results.Show("integers");
    }

    static double[] Doubles()
    {
        double nan = 0.0 / 0.0 + 0;
        return new double[]
        {
            0.0, -0.0, 0.5, -0.5, 0.49999999999999994, -0.49999999999999994, 0.5000000000000001, 1, -1, 0.9999999999999999,
            1.5, -1.5, 2.5, -2.5, 3.5, -3.5, 1e-300, -1e-300, 4.94065645841247E-324, -4.94065645841247E-324, 2.2250738585072014E-308,
            4503599627370495.5, -4503599627370495.5, 4503599627370496, -4503599627370496, 4503599627370497, 4503599627370494.5,
            9007199254740991, 9007199254740992, -9007199254740993, 9223372036854775807, -9223372036854775808, 1e19, 1e300,
            double.MaxValue, double.MinValue, double.PositiveInfinity, double.NegativeInfinity, nan, 3.4028234663852886E+38,
            1.401298464324817E-45, 16777217, 0.1, 1234567.891,
        };
    }

    static void Rounding(ref Results results, in double[] values)
    {
        foreach (double value in values) { results.Mix(Math.Truncate(value)); }
        results.Show("truncate");
        foreach (double value in values) { results.Mix(Math.Floor(value)); }
        results.Show("floor");
        foreach (double value in values) { results.Mix(Math.Ceiling(value)); }
        results.Show("ceiling");
        foreach (double value in values) { results.Mix(Math.Round(value)); }
        results.Show("round");
        foreach (double value in values) { results.Mix(Math.Sqrt(value)); }
        results.Show("sqrt");
        double step = 0.0078125;
        for (int i = -2000; i <= 2000; i++)
        {
            double value = i * step;
            results.Mix(Math.Truncate(value));
            results.Mix(Math.Floor(value));
            results.Mix(Math.Ceiling(value));
            results.Mix(Math.Round(value));
        }

        results.Show("steps");
    }

    static void Pairs(ref Results results, in double[] values)
    {
        foreach (double a in values)
        {
            results.Mix(Math.Abs(a));
            results.Mix(Math.Abs((float)a));
            if (a == a)
            {
                results.Mix(Math.Sign(a));
                results.Mix(Math.Sign((float)a));
            }

            foreach (double b in values)
            {
                results.Mix(Math.Min(a, b));
                results.Mix(Math.Max(a, b));
                results.Mix(Math.Min((float)a, (float)b));
                results.Mix(Math.Max((float)a, (float)b));
            }
        }

        results.Show("pairs");
        foreach (double a in values)
        {
            foreach (double b in values)
            {
                foreach (double c in values)
                {
                    if (!(b > c)) { results.Mix(Math.Clamp(a, b, c)); }
                    if (!((float)b > (float)c)) { results.Mix(Math.Clamp((float)a, (float)b, (float)c)); }
                }
            }
        }

        results.Show("clamp");
    }

    static void Main()
    {
        var results = new Results();
        Integers(ref results);
        double[] values = Doubles();
        Rounding(ref results, in values);
        Pairs(ref results, in values);

        // The official compiler chooses the overload, also if its arguments have different types.
        Console.WriteLine($"{Math.Max(1, 2L)} {Math.Max((byte)200, (sbyte)-5)} {Math.Min('b', 'a')} {(int)(Math.Max(1, 2.5f) * 2)} {Math.Max((uint)1, -1)}");
    }
}

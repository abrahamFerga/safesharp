using System;

static class Program
{
    static void FromLong(long v)
    {
        Console.WriteLine($"{(sbyte)v} {(byte)v} {(short)v} {(ushort)v} {(int)v} {(uint)v} {v} {(ulong)v} {(int)(char)v}");
    }

    static void FromDouble(double v)
    {
        Console.WriteLine($"{(int)v} {(long)v} {(uint)v} {(ulong)v}");
        float f = (float)v;
        Console.WriteLine($"{(int)f} {(long)f} {(uint)f} {(ulong)f}");
    }

    static void FromULong(ulong v)
    {
        double d = v;
        float f = v;
        Console.WriteLine($"{(ulong)d} {(ulong)f} {(long)v} {(int)v}");
    }

    static int Main()
    {
        FromLong(0);
        FromLong(-1);
        FromLong(200);
        FromLong(40000);
        FromLong(3000000000);
        FromLong(long.MaxValue);
        FromLong(long.MinValue);
        FromDouble(0.99);
        FromDouble(-0.99);
        FromDouble(1.5e9);
        FromDouble(-2.7);
        FromDouble(3e9);
        FromDouble(1e19);
        FromDouble(1e300);
        FromDouble(-1e300);
        FromDouble(0.0 / 0.0);
        FromULong(0);
        FromULong(ulong.MaxValue);
        FromULong(9223372036854775808);
        FromULong(16777217);
        byte b = 200;
        double exact = b;
        long wide = b;
        char c = (char)b;
        float single = int.MaxValue;
        Console.WriteLine($"{(int)exact} {wide} {(int)c} {(long)single} {(long)(double)int.MaxValue}");
        return 0;
    }
}

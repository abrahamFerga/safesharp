using System;

static class Program
{
    static double Next(ref double d) { d = -d * 1.5; return d; }

    static int Main()
    {
        double[] values = { 300.7, -1.5, 70000.2, -32769.9, 127.5, 128, 255.99, 256, 65535.5, 65536, 2147483647, 2147483648, 4294967296, -2147483649, 1e300, 0.0 / Zero(), 1 / Zero(), -0.9 };
        foreach (double d in values)
        {
            float f = (float)d;
            Console.Write($"{(sbyte)d} {(byte)d} {(short)d} {(ushort)d} {(int)(char)d} {(sbyte)f} {(byte)f} {(short)f} {(ushort)f} {(int)(char)f};");
            byte b = 200;
            b += (byte)d;
            short s = 100;
            s -= (short)f;
            Console.WriteLine($"{b} {s}");
        }

        byte small = 250;
        small = (byte)(small * 1.5);
        sbyte signed = -100;
        signed = (sbyte)(signed * 2.5f);
        ushort wide = 60000;
        wide = (ushort)(wide + 10000.5);
        double next = 400;
        char c = (char)Next(ref next);
        Console.WriteLine($"{small} {signed} {wide} {(int)c} {(long)next}");
        return 0;
    }

    static double Zero() => 0;
}

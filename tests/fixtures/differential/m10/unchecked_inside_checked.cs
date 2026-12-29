using System;

static class Program
{
    static long Wide(long value) => value;

    static int Main()
    {
        int o = 1;
        byte b = 7;
        long s = 1;
        checked
        {
            int r = unchecked((byte)(300 + o)) + 1;
            long l = unchecked(int.MaxValue + o);
            double d = unchecked(int.MaxValue + o);
            s += unchecked(int.MaxValue + o);
            b += unchecked((byte)(300 + o));
            Console.WriteLine($"{r} {l} {d} {s} {b} {Wide(unchecked(int.MaxValue + o))}");
        }

        unchecked
        {
            long l = checked(int.MaxValue - o);
            b += checked((byte)(200 + o));
            s += checked(o + 1);
            Console.WriteLine($"{l} {b} {s}");
        }

        return b;
    }
}

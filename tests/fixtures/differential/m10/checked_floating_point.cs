using System;

static class Program
{
    static double Of(double value) => value;

    static int Main()
    {
        checked
        {
            Console.WriteLine((byte)Of(255.99));
            Console.WriteLine((byte)Of(-0.99));
            Console.WriteLine((sbyte)Of(-128.99));
            Console.WriteLine((short)Of(32767.99));
            Console.WriteLine((int)Of(2147483647.9999));
            Console.WriteLine((int)Of(-2147483648.9999));
            Console.WriteLine((uint)Of(4294967295.9999));
            Console.WriteLine((long)Of(-9223372036854775808.0));
            Console.WriteLine((long)Of(9223372036854774784.0));
            Console.WriteLine((ulong)Of(18446744073709549568.0));
            Console.WriteLine((ulong)Of(-0.5));
            Console.WriteLine((int)(float)Of(16777217.0));
            Console.WriteLine((float)Of(1e300) == Of(1.0) / Of(0.0));
            Console.WriteLine(Of(1e308) * 10.0 > 1e308);
        }

        // Outside, a number that does not fit has a value.
        Console.WriteLine((int)Of(1e10));
        return 0;
    }
}

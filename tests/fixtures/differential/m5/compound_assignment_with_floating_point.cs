using System;

static class Program
{
    static int Main()
    {
        byte b = 200;
        b *= (byte)2.9;
        short s = 1000;
        int total = 0;
        for (int i = 0; i < 4; i++)
        {
            byte x = 100;
            x = (byte)(x + i * 60.5);
            sbyte y = (sbyte)(i * 60.5f);
            char z = (char)(i * 30000.5);
            s = (short)(s * 3.5);
            total = total * 7 + x + y + z + s;
            Console.Write($"{x} {y} {(int)z} {s} ");
        }

        Console.WriteLine($"{b} {total}");
        return total & 127;
    }
}

using System;

static class Program
{
    static int Main()
    {
        byte b = 250;
        b += 10;
        Console.WriteLine(b);
        b--; b--; b--; b--; b--;
        Console.WriteLine(b);
        sbyte s = sbyte.MaxValue;
        s++;
        Console.WriteLine(s);
        Console.WriteLine(-s);
        s = (sbyte)-s;
        Console.WriteLine(s);
        short h = short.MinValue;
        h--;
        Console.WriteLine(h);
        ushort u = ushort.MaxValue;
        int product = u * u;
        Console.WriteLine(product);
        u++;
        Console.WriteLine(u);
        char c = 'z';
        c++;
        Console.WriteLine(c);
        Console.WriteLine(c + 1);
        c = (char)(c - 3);
        Console.WriteLine(c);
        c += (char)1;
        Console.WriteLine(c);
        byte left = 200, right = 100;
        Console.WriteLine(left + right);
        Console.WriteLine((byte)(left + right));
        Console.WriteLine(~left);
        Console.WriteLine(left << 4);
        left <<= 4;
        Console.WriteLine(left);
        s = -128;
        s >>= 2;
        Console.WriteLine(s);
        s = -128;
        s >>>= 1;
        Console.WriteLine(s);
        Console.WriteLine((sbyte)-1 >>> 28);
        uint big = 1;
        Console.WriteLine(big - 2);
        Console.WriteLine(-big);
        long mixed = big + (long)-5;
        Console.WriteLine(mixed);
        int i = -1;
        Console.WriteLine(i + big);
        Console.WriteLine(1 << 33);
        Console.WriteLine(1L << 33);
        Console.WriteLine(i >> 100);
        return 0;
    }
}

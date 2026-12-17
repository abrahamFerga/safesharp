using System;

static class Program
{
    static int Main()
    {
        Console.WriteLine(true);
        Console.WriteLine(false);
        Console.WriteLine('c');
        Console.WriteLine(0);
        Console.WriteLine(-0);
        Console.WriteLine(int.MinValue);
        Console.WriteLine(int.MaxValue);
        Console.WriteLine(uint.MaxValue);
        Console.WriteLine(long.MinValue);
        Console.WriteLine(long.MaxValue);
        Console.WriteLine(ulong.MaxValue);
        byte b = 255; sbyte s = -128; short h = -32768; ushort u = 65535;
        Console.WriteLine(b);
        Console.WriteLine(s);
        Console.WriteLine(h);
        Console.WriteLine(u);
        Console.Write(b); Console.Write(s); Console.Write(h); Console.Write(u);
        Console.Write(true); Console.Write('x'); Console.Write("y"); Console.Write(-1L); Console.Write(1UL); Console.Write(2U);
        Console.WriteLine();
        Console.WriteLine($"{b}{s}{h}{u}{true}{'x'}{"y"}{-1L}{1UL}{2U}");
        Console.WriteLine($"");
        Console.Write($"a{1}b");
        Console.WriteLine($"only text");
        return 0;
    }
}

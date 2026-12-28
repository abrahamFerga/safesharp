using System;
using System.Text;

sealed class Counter
{
    private int _calls;

    public int Next() => ++_calls;
}

static class Program
{
    static void Main()
    {
        var c = new Counter();
        int n = 42;
        long big = long.MinValue;
        string name = "ab" + n;
        string? none = n > 0 ? null : "x";
        Console.WriteLine($"[{n,6}] [{n,-6}] [{n,1}] [{n:D5}] [{-n:D5}] [{n:X}] [{n:x8}] [{-n:X}] [{n:B}] [{n:b10}] [{n:G}] [{n:D}]");
        Console.WriteLine($"[{n,8:X4}] [{n,-8:X4}] [{big:X}] [{big:D25}] [{big,30}] [{name,8}] [{name,-8}] [{none,3}] [{true,6}] [{'c',-3}] [{null,2}]");
        Console.WriteLine($"[{$"{n}{name}",9}] [{n + 1,4}] [{c.Next()}{c.Next(),3}{c.Next():D2}] [{"const",7}]");
        sbyte tiny = -1;
        short small = -2;
        Console.WriteLine($"{tiny:X} {tiny:x4} {tiny:B} {small:X} {(byte)200:X} {(ushort)65535:D7} {uint.MaxValue:X} {ulong.MaxValue:X} {ulong.MaxValue:D22}");
        Console.WriteLine(n.ToString("X") + " " + n.ToString("D4") + " " + tiny.ToString("x") + " " + big.ToString("G") + " " + n.ToString("") + " " + ulong.MaxValue.ToString("B"));

        var text = new StringBuilder();
        text.Append($"[{n,5}] [{n:X3}] [{n,-6:x3}] [{name,6}] [{none,2}]");
        text.AppendLine($"{text.Length,4}{text.Length:D4}");
        Console.Write(text.ToString());
        for (int i = 0; i < 3; i++)
        {
            string row = $"{i,3}|{i * i,-4}|{i:D2}";
            Console.WriteLine(row);
        }
    }
}

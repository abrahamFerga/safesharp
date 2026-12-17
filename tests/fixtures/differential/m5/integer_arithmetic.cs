using System;

static class Program
{
    static void Show(long a) { Console.Write(a); Console.Write(' '); }
    static void ShowUnsigned(ulong a) { Console.Write(a); Console.Write(' '); }

    static void Int(int a, int b)
    {
        Show(a + b); Show(a - b); Show(a * b); Show(a / b); Show(a % b); Show(a & b); Show(a | b); Show(a ^ b);
        Show(a << b); Show(a >> b); Show(a >>> b); Show(-a); Show(~a); Show(+a);
        Console.WriteLine($"{a < b} {a <= b} {a > b} {a >= b} {a == b} {a != b}");
    }

    static void UInt(uint a, uint b)
    {
        ShowUnsigned(a + b); ShowUnsigned(a - b); ShowUnsigned(a * b); ShowUnsigned(a / b); ShowUnsigned(a % b);
        ShowUnsigned(a & b); ShowUnsigned(a | b); ShowUnsigned(a ^ b); ShowUnsigned(a << (int)b); ShowUnsigned(a >> (int)b);
        ShowUnsigned(a >>> (int)b); Show(-a); ShowUnsigned(~a);
        Console.WriteLine($"{a < b} {a <= b} {a > b} {a >= b} {a == b} {a != b}");
    }

    static void Long(long a, long b)
    {
        Show(a + b); Show(a - b); Show(a * b); Show(a / b); Show(a % b); Show(a & b); Show(a | b); Show(a ^ b);
        Show(a << (int)b); Show(a >> (int)b); Show(a >>> (int)b); Show(-a); Show(~a);
        Console.WriteLine($"{a < b} {a <= b} {a > b} {a >= b} {a == b} {a != b}");
    }

    static void ULong(ulong a, ulong b)
    {
        ShowUnsigned(a + b); ShowUnsigned(a - b); ShowUnsigned(a * b); ShowUnsigned(a / b); ShowUnsigned(a % b);
        ShowUnsigned(a & b); ShowUnsigned(a | b); ShowUnsigned(a ^ b); ShowUnsigned(a << (int)b); ShowUnsigned(a >> (int)b);
        ShowUnsigned(a >>> (int)b); ShowUnsigned(~a);
        Console.WriteLine($"{a < b} {a <= b} {a > b} {a >= b} {a == b} {a != b}");
    }

    static int Main()
    {
        Int(int.MaxValue, 2);
        Int(int.MinValue, 33);
        Int(-7, 3);
        Int(7, -3);
        Int(5, 5);
        UInt(uint.MaxValue, 2);
        UInt(3, 4000000000);
        UInt(0, 1);
        Long(long.MaxValue, 2);
        Long(long.MinValue, 65);
        Long(-7, 3);
        ULong(ulong.MaxValue, 10);
        ULong(1, ulong.MaxValue);
        return 0;
    }
}

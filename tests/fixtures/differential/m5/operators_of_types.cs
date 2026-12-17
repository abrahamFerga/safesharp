using System;

struct Money
{
    public long Cents;
    public Money(long cents) { Cents = cents; }
    public static Money operator +(Money a, Money b) => new(a.Cents + b.Cents);
    public static Money operator -(Money a, Money b) => new(a.Cents - b.Cents);
    public static Money operator *(Money a, int factor) => new(a.Cents * factor);
    public static long operator /(Money a, Money b) => a.Cents / b.Cents;
    public static Money operator ~(Money a) => new(~a.Cents);
    public static bool operator !(Money a) => a.Cents == 0;
    public static Money operator +(Money a) { Console.Write("plus "); return a; }
    public static bool operator <=(Money a, Money b) => a.Cents <= b.Cents;
    public static bool operator >=(Money a, Money b) => a.Cents >= b.Cents;
    public static Money operator <<(Money a, int by) => new(a.Cents << by);
}

static class Program
{
    static Money Trace(long cents) { Console.Write($"{cents} "); return new(cents); }

    static int Main()
    {
        var a = Trace(10) + Trace(5) * 3 - Trace(1);
        Console.WriteLine(a.Cents);
        a += new Money(6);
        a *= 2;
        a <<= 1;
        Console.WriteLine(a.Cents);
        Console.WriteLine((~+a).Cents);
        Console.WriteLine($"{!a} {!default(Money)} {a <= a} {a >= new Money(1000)}");
        var all = new Money[2];
        int i = 0;
        all[i++] += new Money(4);
        all[i] = all[0] + all[0];
        return (int)((all[1] * 100) / all[0]);
    }
}

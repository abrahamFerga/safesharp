using System;
using System.Collections.Generic;

struct Money
{
    public int Cents;

    public static Money operator +(Money a, Money b) => new Money { Cents = a.Cents + b.Cents };
}

static class Program
{
    static void Main()
    {
        Money? a = new Money { Cents = 1 };
        var b = a + a;
        Console.WriteLine(b.HasValue);
    }
}

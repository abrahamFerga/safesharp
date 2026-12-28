using System;
using System.Collections.Generic;
using System.Text;

enum Level : byte { Low = 1, High = 200 }

struct Numbers
{
    public int A;
    public int B;
}

struct Money
{
    public int Cents;

    public static Money operator +(Money a, Money b) => new Money { Cents = a.Cents + b.Cents };
}

sealed class Account
{
    private int _count = checked(1 + 2);

    public int Count
    {
        get => _count;
        set => _count = checked(value * 2);
    }

    public short this[int index]
    {
        get => (short)(index + _count);
        set => _count = value + index;
    }
}

static class Program
{
    const int Wrapped = unchecked(int.MaxValue + 1);

    static int Next(ref int calls) => ++calls;

    static int Sum(Numbers numbers) => checked(numbers.A + numbers.B);

    static int Main()
    {
        int calls = 0;
        var account = new Account();
        var list = new List<int> { 5, int.MaxValue };
        var bytes = new byte[] { 250, 1 };
        var map = new Dictionary<string, long> { ["a"] = long.MaxValue - 1 };
        checked
        {
            account.Count++;
            Console.WriteLine(account.Count);
            account.Count += 1;
            Console.WriteLine(account.Count);
            account[Next(ref calls)] += 2;
            Console.WriteLine(account.Count + calls);
            list[Next(ref calls) - 2] -= 10;
            Console.WriteLine(list[0]);
            bytes[Next(ref calls) - 3] += 5;
            Console.WriteLine(bytes[0]);
            map["a"] += 1;
            Console.WriteLine(map["a"] == long.MaxValue);
            Console.WriteLine(bytes[1]-- + bytes[1]);

            // The operators are methods, so their own text decides.
            var money = new Money { Cents = int.MaxValue } + new Money { Cents = 1 };
            Console.WriteLine(money.Cents);

            int i = 0;
            for (; i < 3; i++)
            {
                calls += i switch { 0 => 1 + i, _ => i * 2 };
            }

            Console.WriteLine(calls);
            Console.WriteLine($"{calls + 1}{-calls}{(char)(calls + 60)}");
            Level level = (Level)(calls + 190);
            Console.WriteLine(level == Level.High);
            Console.WriteLine((sbyte)((int)level - 73));
            Console.WriteLine(Wrapped);
            Console.WriteLine(Sum(new Numbers { A = int.MaxValue, B = -1 }));
            Console.WriteLine(5.5 + calls * 2.0 > 1e3 ? 1 : 0);
            uint big = 4000000000;
            Console.WriteLine(big + calls);
            Console.WriteLine(big * 1L * 4);
            long product = 1L << 62;
            Console.WriteLine(product - 1 + product);
            var text = new StringBuilder();
            text.Append(calls * 1000).Append((char)('a' + 1));
            Console.WriteLine(text.ToString());
        }

        return unchecked((byte)(list[1] + 3));
    }
}

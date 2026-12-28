using System;

struct Point
{
    public int X;
}

sealed class Holder
{
    public int Value = 3;
    public Point Place;
    public int Double => Value * 2;
}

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
        Console.WriteLine($"{((sbyte)-128).CompareTo((sbyte)127)} {((byte)1).CompareTo((byte)200)} {((short)-5).CompareTo((short)5)} {((ushort)9).CompareTo((ushort)1)} {5.CompareTo(7)} {5u.CompareTo(5u)} {long.MinValue.CompareTo(1L)} {ulong.MaxValue.CompareTo(1UL)} {'b'.CompareTo('a')} {true.CompareTo(false)} {false.CompareTo(true)}");
        double nan = double.NaN;
        Console.WriteLine($"{nan.CompareTo(1.0)} {1.0.CompareTo(nan)} {nan.CompareTo(nan)} {0.0.CompareTo(-0.0)} {nan.Equals(nan)} {1.5f.CompareTo(2.5f)} {float.NaN.Equals(float.NaN)} {0.0.Equals(-0.0)}");
        Console.WriteLine($"{5.Equals(5)} {5L.Equals(6)} {'a'.Equals('a')} {true.Equals(false)} {((byte)3).Equals((byte)3)}");

        // C# passes the address of the number, so the method sees what the argument stores.
        int x = 1;
        Console.WriteLine(x.CompareTo(x = 5));
        var holder = new Holder();
        Console.WriteLine($"{holder.Value.CompareTo(holder.Value++)} {holder.Double.CompareTo(8)} {holder.Place.X.CompareTo(holder.Place.X -= 1)}");
        int[] numbers = { 4, 5 };
        Console.WriteLine($"{numbers[c.Next()].CompareTo(numbers[0])} {c.Next().CompareTo(c.Next())} {(x + 1).CompareTo(x)}");
    }
}

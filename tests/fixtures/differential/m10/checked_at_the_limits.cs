using System;

enum Small : byte { None, All = 255 }

struct Counter { public sbyte Count; }

static class Program
{
    static int One() => 1;

    static int Wraps(int value) => value + 1;

    static int Main()
    {
        int max = int.MaxValue;
        int min = int.MinValue;
        long longMax = long.MaxValue;
        ulong all = ulong.MaxValue;
        uint half = 0x8000_0000;
        checked
        {
            Console.WriteLine(max - One() + One());
            Console.WriteLine(min + One() - One());
            Console.WriteLine(min / One());
            Console.WriteLine(-(min + One()));
            Console.WriteLine(65535 * 32768L + max);
            Console.WriteLine(longMax - 1 + One());
            Console.WriteLine(all - 1 + 1UL);
            Console.WriteLine(half + (half - 1));
            Console.WriteLine(-half);
            Console.WriteLine((sbyte)(-128 * One()));
            Console.WriteLine((byte)(255 * One()));
            Console.WriteLine((ushort)(65535 * One()));
            Console.WriteLine((short)(-32768 * One()));
            Console.WriteLine((int)(char)(65535 * One()));
            Console.WriteLine((uint)(4294967295L * One()));
            Console.WriteLine((ulong)longMax);
            Console.WriteLine((byte)Small.All);
            Console.WriteLine((int)(Small)(254 + One()));

            // A method has the context of its own text.
            Console.WriteLine(Wraps(max));
            Console.WriteLine(unchecked(max + One()));
            Console.WriteLine(checked(unchecked(max + One()) + 0));
            unchecked
            {
                Console.WriteLine(min - One());
                Console.WriteLine((byte)(300 * One()));
            }

            // Shifts, comparisons and bits never overflow.
            Console.WriteLine(max << One());
            Console.WriteLine(~max);
            Console.WriteLine(min >>> 1);
        }

        var counter = new Counter { Count = 126 };
        checked { counter.Count++; }
        counter.Count++;
        Console.WriteLine(counter.Count);
        byte small = 250;
        checked { small += 5; }
        small += 5;
        Console.WriteLine(small);
        char letter = 'y';
        checked { ++letter; }
        Console.WriteLine(letter);
        return checked((int)(42L * One()));
    }
}

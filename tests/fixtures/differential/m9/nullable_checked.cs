using System;

record struct Point(int X, long Y);

static class Program
{
    static long? Same(long? value) => value;

    static void Main()
    {
        int? a = int.MaxValue;
        int? b = 1;
        int? none = null;
        byte? small = 250;
        long? big = 1L << 40;
        Console.WriteLine($"{unchecked(a + b)!.Value} {checked(a - b)!.Value} {checked(a + none) == null} {checked(none * 5) == null} {checked(-none) == null}");

        checked
        {
            a -= 5;
            a++;
            small += 5;
            none++;
            none += 7;
            b = -b;
            Console.WriteLine($"{a!.Value} {small!.Value} {none == null} {b!.Value}");
            unchecked
            {
                small++;
                a += 100;
            }

            Console.WriteLine($"{a!.Value} {small!.Value}");
            Console.WriteLine($"{((int?)Same(7))!.Value} {(int?)Same(null) == null} {unchecked((int?)big)!.Value} {(int)Same(9)!}");
        }

        // The conversion is outside of 'checked'.
        int? cut = (int?)checked(big + 3);
        Console.WriteLine(cut!.Value);

        (long, long) wide = (1L << 33, 2);
        var narrow = ((int, int))wide;
        var bytes = ((byte, byte))(wide.Item2 + 255, 3);
        Console.WriteLine($"{narrow.Item1} {narrow.Item2} {bytes.Item1}");

        float? f = 1e10f;
        uint? u = 3;
        checked
        {
            u -= 3;
            ulong? w = u;
            Console.WriteLine($"{((long?)f)!.Value} {u!.Value} {w!.Value}");
        }

        var p = new Point(1, 2) with { X = checked(narrow.Item2 + 1) };
        Console.WriteLine(p.X);
    }
}

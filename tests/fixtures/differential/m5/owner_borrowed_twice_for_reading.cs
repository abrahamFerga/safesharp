using System;

sealed class Pair { public int A = 3; public int B = 4; public int Sum() => A + B; }

static class Program
{
    static int Read(in Pair a, in Pair b, in int c) => a.A * 100 + b.B * 10 + c;

    static int Main()
    {
        var pair = new Pair();
        ref readonly Pair first = ref pair;
        ref readonly Pair second = ref first;
        ref readonly int field = ref second.A;
        int result = Read(in first, in pair, in field) + pair.Sum() + first.Sum();
        Console.WriteLine(result);
        return result % 100;
    }
}

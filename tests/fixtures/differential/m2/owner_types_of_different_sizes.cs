using System;

sealed class Tiny { public bool On; }
sealed class Small { public int A; }
sealed class Mixed { public bool A; public int B; public bool C; public bool D; public int E; }
sealed class Large { public int A; public int B; public int C; public int D; public int E; public bool F; }
static class Program
{
    static int FromLarge(Large l) { if (l.F) { return l.A + l.E; } return 0; }
    static int FromMixed(Mixed m) { if (m.D && !m.C && !m.A) { return m.B * m.E; } return 0; }
    static int Main()
    {
        var small = new Small();
        var large = new Large();
        var tiny = new Tiny();
        var mixed = new Mixed();
        large.F = true;
        large.E = 9;
        large.A = 1;
        mixed.E = 7;
        mixed.D = true;
        mixed.B = 3;
        tiny.On = true;
        small.A = 100;
        int total = FromLarge(large) + FromMixed(mixed);
        if (tiny.On) { total = total + small.A; }
        Console.WriteLine(total);
        return total % 100;
    }
}

using System;

static class Program
{
    static ref int First(ref int a, scoped ref int b)
    {
        b = b + a;
        return ref a;
    }

    static int Main()
    {
        int x = 1;
        int y = 2;
        ref int r = ref First(ref x, ref y);
        y = y * 10;
        r = r + 4;
        First(ref x, ref y) += 100;
        Console.Write($"{x} {y}");
        return (x + y) % 100;
    }
}

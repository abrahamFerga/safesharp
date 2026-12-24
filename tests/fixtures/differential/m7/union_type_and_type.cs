using System;

union U(int, bool);

static class Program
{
    static int F(U u) => u is int n ? n > 3 ? 1 : 2 : 3;

    static int Main()
    {
        U u = 5;
        Console.WriteLine($"{u is int and int} {u is (int or bool) and int} {u is not (bool or int)}");
        return F(u) * 100 + F(2) * 10 + F(true);
    }
}

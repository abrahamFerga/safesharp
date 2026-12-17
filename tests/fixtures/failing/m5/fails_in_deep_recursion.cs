using System;

static class Program
{
    static int Down(int n) => n == 0 ? 1 / n : Down(n - 1) + 1;
    static int Main()
    {
        Console.Write("before ");
        return Down(1000);
    }
}

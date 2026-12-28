using System;

static class Program
{
    static int Main()
    {
        double zero = 0;
        Console.WriteLine((int)(zero / zero));
        return checked((int)(zero / zero));
    }
}

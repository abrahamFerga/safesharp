using System;
using static H;

static class H
{
    public static void W(int v)
    {
        Console.Write(v + " ");
    }

    public static void W(string? v)
    {
        Console.Write("[" + (v ?? "null") + "] ");
    }

    public static void W(bool v)
    {
        Console.Write(v ? "T " : "F ");
    }
}

static class Program
{
    static void Main()
    {
        double d = 1;
        W(d is 1.0);
        W(d is double.NaN);
        switch (d)
        {
            case 1:
                W(1);
                break;
        }

        W(d switch
        {
            0.5 => 1,
            _ => 2
        });
        Console.WriteLine();
    }
}

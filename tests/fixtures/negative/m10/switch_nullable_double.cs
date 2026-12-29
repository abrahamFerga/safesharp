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
        double? d = 1.5;
        switch (d)
        {
            case null:
                W(0);
                break;
            case 1.5:
                W(1);
                break;
        }

        Console.WriteLine();
    }
}

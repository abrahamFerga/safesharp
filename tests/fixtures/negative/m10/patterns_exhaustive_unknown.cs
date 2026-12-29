using System;
using static H;

static class U
{
    public static int B(bool a, bool b)
    {
        switch ((a, b))
        {
            case (true, _):
                return 1;
            case (false, _):
                return 2;
        }
    }
}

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
        W(U.B(true, false));
        Console.WriteLine();
    }
}

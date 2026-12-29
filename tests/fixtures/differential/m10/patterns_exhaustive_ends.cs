using System;
using static H;

static class U
{
    public static int A(int? n)
    {
        switch (n)
        {
            case null:
                return 0;
            case { } v:
                return v;
        }
    }

    public static int B(bool a, bool b)
    {
        switch ((a, b))
        {
            case (true, _):
                return 1;
            case (false, true):
                return 2;
            default:
                return 3;
        }
    }

    public static int C((int, int) t)
    {
        switch (t)
        {
            case (0, _):
                return 1;
            case (_, _):
                return 2;
        }
    }

    public static int D((int, string? ) t)
    {
        switch (t)
        {
            case var (a, b):
                return a;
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
        W(U.A(null));
        W(U.A(3));
        W(U.B(true, false));
        W(U.B(false, false));
        W(U.C((1, 0)));
        W(U.D((4, null)));
        Console.WriteLine();
    }
}

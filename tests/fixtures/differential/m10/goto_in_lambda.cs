using System;
using static H;

static class U
{
    public static int Do(int n, Func<int, int> f)
    {
        int s = 0;
        for (int i = 0; i < n; i++)
            s += f(i);
        return s;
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
        W(U.Do(4, x =>
        {
            for (int i = 0; i < 5; i++)
            {
                for (int j = 0; j < 5; j++)
                {
                    if (i * j == x)
                        goto found;
                }
            }

            return 100;
            found:
                return x;
        }));
        W(U.Do(3, x =>
        {
            switch (x)
            {
                case 0:
                    goto end;
                case 1:
                {
                    var(a, b) = (x, 2);
                    if (a < b)
                        goto end;
                    break;
                }
            }

            return 7;
            end:
                return 1;
        }));
        Console.WriteLine();
    }
}

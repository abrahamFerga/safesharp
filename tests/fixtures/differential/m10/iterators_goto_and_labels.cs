using System;
using System.Collections.Generic;
using static H;

static class U
{
    public static IEnumerable<int> G(int n)
    {
        int i = 0;
        if (n == 0)
        {
            goto done;
        }

        yield return i;
        if (n > 2)
        {
            goto end;
        }

        yield return 7;
        end:
            yield return 8;
        done:
            yield return 9;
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
        foreach (int a in U.G(3))
        {
            foreach (int b in U.G(2))
            {
                if (b == 9)
                {
                    goto next;
                }

                W(a * 10 + b);
                next:
                    W("n");
                if (a == 8)
                {
                    goto outer;
                }
            }

            W("y");
            outer:
                W("x");
        }

        Console.WriteLine();
    }
}

using System;
using System.Collections.Generic;
using static H;

static class U
{
    public static IEnumerable<int> G(string? s, int n)
    {
        if (s is { Length: var len } && len > 1 && s[1..] is { Length: > 0 } rest)
        {
            yield return len;
            W2(rest);
            yield return rest.Length + n;
        }

        switch (n)
        {
            case var m when m > 1:
                yield return m;
                W2("m" + m);
                break;
            case var k:
                yield return -k;
                W2("k" + k);
                break;
        }

        W2(s ?? "null");
    }

    static void W2(string s) => Console.Write("<" + s + ">");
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
        foreach (int a in U.G("abc", 1))
        {
            foreach (int b in U.G("ax", a))
            {
                W(a * 100 + b);
                if (b > 2)
                {
                    break;
                }
            }

            foreach (int c in U.G(null, 3))
            {
                W(c);
            }
        }

        Console.WriteLine();
    }
}

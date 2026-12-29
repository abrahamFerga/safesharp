using System;
using static H;

sealed class C(int start, int[] xs)
{
    public int A = U.Do(3, i => i + start);
    public int B = U.Do(xs.Length, i => xs[i]);
    public int Later() => A;
}

sealed class D(Func<int, int> f)
{
    public int R = f(3);
}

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
        var c = new C(5, [1, 2, 9]);
        W(c.A);
        W(c.B);
        W(c.Later());
        int k = 4;
        W(new D(x => x * k).R);
        Console.WriteLine();
    }
}

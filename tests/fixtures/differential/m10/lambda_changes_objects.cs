using System;
using System.Collections.Generic;
using static H;

sealed class A
{
    public int V;
    public A? N;
    public List<int> L = [];
    public void Grow() => V++;
    public int Next() => ++V;
}

interface I
{
}

sealed class Sq : I
{
    public int S;
}

sealed class Ci : I
{
    public int R;
}

static class U
{
    public static void Do(Action f)
    {
        f();
        f();
    }
}

sealed class N
{
    public int V;
    public string S = "";
    public N? X;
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
        A? o = new A();
        U.Do(() =>
        {
            if (o is A q)
                q.V += 3;
        });
        W(o?.V ?? 0);
        U.Do(() =>
        {
            if (o is { N: null } q)
                q.Grow();
        });
        W(o?.V ?? 0);
        U.Do(() => o?.Grow());
        W(o?.V ?? 0);
        U.Do(() => o?.L.Add(4));
        W(o?.L.Count ?? 0);
        U.Do(() => W(o?.Next() ?? 0));
        W(o?.V ?? 0);
        I i = new Sq
        {
            S = 2
        };
        U.Do(() =>
        {
            if (i is Sq s)
                s.S *= 3;
            else if (i is Ci c)
                c.R = 1;
        });
        if (i is Sq z)
            W(z.S);
        U.Do(() =>
        {
            switch (i)
            {
                case Sq { S: > 100 } s:
                    s.S = 1;
                    break;
                case Sq s when s.S > 3:
                    s.S = 200;
                    break;
            }
        });
        if (i is Sq y)
            W(y.S);
        A a = new A
        {
            N = new A()
        };
        U.Do(() =>
        {
            if (a.N is { } n)
                n.V++;
        });
        W(a.N!.V);
        U.Do(() => a.N?.Grow());
        W(a.N!.V);
        Console.WriteLine();
    }
}

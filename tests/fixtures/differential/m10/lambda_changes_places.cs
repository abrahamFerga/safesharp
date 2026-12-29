using System;
using System.Collections.Generic;
using static H;

struct P2
{
    public int X;
    public int Y;
    public void Move() => X++;
}

static class U
{
    public static void Do(Action f)
    {
        f();
        f();
    }

    public static void Set(ref int x) => x += 5;
    public static void Out(out int x) => x = 9;
    public static int Ap(this List<int> l, int v)
    {
        l.Add(v);
        return l.Count;
    }

    public static void Fill(int[] r)
    {
    }

    public static int S(params int[] v) => v.Length;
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
        int[] r = [1, 2, 3];
        U.Do(() =>
        {
            ref int x = ref r[0];
            x += 2;
        });
        W(r[0]);
        U.Do(() => U.Set(ref r[2]));
        W(r[2]);
        U.Do(() => U.Out(out r[1]));
        W(r[1]);
        P2 p = new P2();
        U.Do(() => p.Move());
        W(p.X);
        U.Do(() => p = p with { Y = p.X + p.Y });
        W(p.Y);
        List<int> l = [];
        U.Do(() => W(l.Ap(3)));
        W(l.Count);
        U.Do(() =>
        {
            foreach (int i in l)
                p.X += i;
        });
        W(p.X);
        string s = "a";
        U.Do(() => s += s[^1]);
        W(s);
        U.Do(() => s = s[1..]);
        W(s);
        int? n = 1;
        U.Do(() => n++);
        W(n ?? 0);
        U.Do(() => n += null);
        W(n is null);
        (int A, P2 B) t = default;
        U.Do(() => t.B.Move());
        W(t.B.X);
        U.Do(() => (t.A, _) = (t.A + 1, 0));
        W(t.A);
        U.Do(() => l[^1] = 8);
        W(l[^1]);
        U.Do(() => l[^1]++);
        W(l[^1]);
        List<int?> ln = [null ];
        U.Do(() => ln[^1] ??= 4);
        W(ln[0] ?? 0);
        W(U.S(r[^1], l[^1]));
        Console.WriteLine();
    }
}

using System;
using SafeSharp;
using System.Collections.Generic;
using static H;

sealed class Nd
{
    public int V;
    public int? [] A = [null, 4];
    public Shared<Nd>? N;
    public string? T;
    public int? this[int i] => i == 0 ? null : V + i;
    public int? Q(int k) => k > V ? k : null;
}

struct St
{
    public Shared<Nd>? N;
    public int? K;
}

static class U
{
    public static Shared<Nd>? Mk(int v)
    {
        W(v);
        return v == 0 ? null : new Shared<Nd>(new Nd { V = v });
    }

    public static St? Ns(bool b)
    {
        if (b)
            return new St
            {
                K = 2
            };
        return null;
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
    public static string Q(string s)
    {
        Console.Write("Q" + s + " ");
        return s;
    }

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
        Shared<Nd>? n = U.Mk(2);
        W(n?.Value.A[1] ?? 0);
        W(n?.Value.A[^2] ?? 8);
        W(n?.Value[0] ?? 7);
        W(n?.Value.Q(9) ?? 0);
        W(n?.Value.N?.Value.V ?? 6);
        foreach (var x in new List<Shared<Nd>?>
        {
            n,
            null
        }

        )
            W(x?.Value.V ?? -1);
        (int A, Shared<Nd>? S) t = (1, n);
        W(t.S?.Value.V ?? 0);
        (t.A, t.S) = (2, U.Mk(3));
        W(t.S?.Value.V ?? 0);
        t.S = null;
        t.S ??= n;
        W(t.S == n);
        St s = new St
        {
            N = n
        };
        W(s.N?.Value.V ?? 0);
        s = s with
        {
            N = U.Mk(4),
            K = s.N?.Value.V
        };
        W(s.K ?? 0);
        s.K ??= 3;
        W(s is { N.Value.V: 4, K: 2 });
        goto end;
        end:
            W($"{n?.Value.V}|{n?.Value.T}|{s.N?.Value.V + 1}");
        W(nameof(n));
        var d = new Dictionary<string, Shared<Nd>>();
        if (n != null)
            d["a"] = n;
        if (d.TryGetValue("a", out var f))
            W(f.Value.V);
        W(d.TryGetValue("b", out var g) ? g.Value.V : -2);
        List<(int, Shared<Nd>? )> lt = [(1, n), (2, null)];
        foreach (var(a, b)in lt)
            W(a + (b?.Value.V ?? 50));
        W(lt[^1].Item2 is null);
        W(lt[^2] is (1, { Value.V: 2 }));
        Console.WriteLine();
    }
}

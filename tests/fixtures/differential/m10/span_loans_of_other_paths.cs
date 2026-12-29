using System;
using SafeSharp;

static class Program
{
    static Span<int> Rest(Span<int> s) => s.Length == 0 ? s : s.Slice(1);

    static ReadOnlySpan<int> Longer(ReadOnlySpan<int> s, ReadOnlySpan<int> t) => s.Length > t.Length ? s : t;

    static int Sum(ReadOnlySpan<int> s)
    {
        int sum = 0;
        foreach (int x in s)
        {
            sum = sum * 3 + x;
        }

        return sum;
    }

    static int[] Numbers(int count)
    {
        var all = new int[count];
        for (int i = 0; i < count; i++)
        {
            all[i] = i % 3;
        }

        return all;
    }

    static int Loans1(int[] a, int[] b, int[] c, int[] d, int n)
    {
        Span<int> x = a; Span<int> y = c; ReadOnlySpan<int> r = b; ReadOnlySpan<int> q = [3, 4, 5, 6];
        n += y[0];
        r = Longer(r, q);
        x = Rest(y);
        while (n < 0)
        {
            n++;
            {
                int[] c0 = { 1, 2, 3 };
                y = x;
            }
        }
        {
            ref int p1 = ref a[0];
            n += b[0];
            y[0] = 1;
            x = y;
            p1 = 2;
        }
        n += y[0];
        q = r;
        return n + Sum(a) + Sum(b) + Sum(c) + Sum(d);
    }

    static int Loans2(int[] a, int[] b, int[] c, int[] d, int n)
    {
        Span<int> x = d; Span<int> y = c; ReadOnlySpan<int> r = [3, 4, 5]; ReadOnlySpan<int> q = [3, 4, 5, 6];
        y = x;
        n += b[0];
        while (n < 5)
        {
            n++;
            n += 2;
            Spans.Split(y, 1, out x, out y);
            while (n < 0)
            {
                n++;
                Spans.Split(a, 1, out _, out y);
                return n;
            }
        }
        if (n > 2)
        {
            {
                ref int p2 = ref a[0];
                n++;
                p2 = 2;
            }
            r = q.Slice(1);
            a[0] = 1;
        }
        y = n > 3 ? x.Slice(1) : b.AsSpan(1);
        y = b;
        {
            ref int p3 = ref x[0];
            r = new int[] { n, n };
            b[0] = 1;
            p3 = 2;
        }
        return n + Sum(a) + Sum(b) + Sum(c) + Sum(d);
    }

    static int Loans3(int[] a, int[] b, int[] c, int[] d, int n)
    {
        Span<int> x = a; Span<int> y = c; ReadOnlySpan<int> r = b; ReadOnlySpan<int> q = [3, 4, 5, 6];
        x = y;
        while (n < 0)
        {
            n++;
            while (n < 3)
            {
                n++;
                a[0] = 1;
                n++;
                if (n > 7) { break; }
            }
            {
                int[] c0 = { 1, 2, 3 };
                n++;
            }
            y = Rest(x);
            if (n > 7) { break; }
        }
        if (n > 2)
        {
            n += 2;
        }
        {
            int[] c1 = { 1, 2, 3 };
            y[0] = 1;
            while (n < 6)
            {
                n++;
                y = new int[] { n, n };
                n += q[0];
                c1[0] = 1;
            }
            a[0] = 1;
        }
        return n + Sum(a) + Sum(b) + Sum(c) + Sum(d);
    }

    static int Loans4(int[] a, int[] b, int[] c, int[] d, int n)
    {
        int[] e = new int[n % 3 == 0 ? 4 : 0];
        Span<int> x = a; Span<int> y = c; ReadOnlySpan<int> r = b; ReadOnlySpan<int> q = e;
        n += y[0];
        Spans.Split(x, 1, out y, out _);
        {
            int[] c1 = { 1, 2, 3 };
            n += r[0];
            foreach (int v2 in q)
            {
                n += v2;
                n += 2;
                n += 2;
                x = Rest(y);
            }
        }
        n += r[0];
        while (n < 3)
        {
            n++;
            r = [1, 2];
            if (n > 2)
            {
                n++;
            }
            else
            {
                n++;
                n++;
                n++;
            }
            Spans.Split(x, 1, out x, out _);
            return n;
        }
        a[0] = 1;
        {
            int[] c4 = { 1, 2, 3 };
            q = new int[] { n, n };
            {
                int[] c6 = { 1, 2, 3 };
                r = new int[] { n, n };
            }
            return n + Sum(a) + Sum(b) + Sum(c) + Sum(d);
        }
    }

    static int Loans5(int[] a, int[] b, int[] c, int[] d, int n)
    {
        int[] e = new int[n % 3 == 0 ? 4 : 0];
        Span<int> x = a; Span<int> y = c; ReadOnlySpan<int> r = b; ReadOnlySpan<int> q = e;
        y = b;
        y = new int[] { n, n };
        n += y[0];
        x = y;
        while (n < 1)
        {
            n++;
            n += 2;
            q = a;
        }
        foreach (int v1 in q)
        {
            n += v1;
            n += 2;
            Spans.Split(x, 1, out y, out _);
            n += a[0];
        }
        if (n > 2)
            n++;
        else
            q = n > 3 ? y.Slice(1) : y.Slice(0, 1);
        return n + Sum(a) + Sum(b) + Sum(c) + Sum(d);
    }

    static int Loans6(int[] a, int[] b, int[] c, int[] d, int n)
    {
        Span<int> x = a; Span<int> y = c; ReadOnlySpan<int> r = b; ReadOnlySpan<int> q = [3, 4, 5, 6];
        n += y[0];
        q = Longer(r, q);
        x = y.Slice(1);
        if (n > 2)
        {
            while (n < 8)
            {
                n++;
                y = a;
                n += y[0];
                y = x;
                if (n > 7) { break; }
            }
            {
                int[] c0 = { 1, 2, 3 };
                n++;
            }
            r = a;
        }
        q = y;
        r = n > 3 ? a : a;
        {
            int[] c1 = { 1, 2, 3 };
            y[0] = 1;
            n += c1[0];
            n += 2;
        }
        q = r;
        return n + Sum(a) + Sum(b) + Sum(c) + Sum(d);
    }

    static void Show(int number, int n)
    {
        int[] a = Numbers(20);
        int[] b = Numbers(21);
        int[] c = Numbers(22);
        int[] d = Numbers(23);
        int result = number switch
        {
            1 => Loans1(a, b, c, d, n),
            2 => Loans2(a, b, c, d, n),
            3 => Loans3(a, b, c, d, n),
            4 => Loans4(a, b, c, d, n),
            5 => Loans5(a, b, c, d, n),
            _ => Loans6(a, b, c, d, n),
        };
        Console.Write($"{result} ");
    }

    static int Main()
    {
        // The generator of random spans found these methods. Rust rejects them, but no path has a conflict. The numbers lead over the paths.
        for (int number = 1; number <= 6; number++)
        {
            for (int n = -9; n < 10; n++)
            {
                Show(number, n);
            }

            Console.WriteLine();
        }

        return 0;
    }
}

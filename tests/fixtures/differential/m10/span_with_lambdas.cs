using System;

static class Program
{
    static int Apply(Func<int, int> f, int n) => f(n) + f(n + 1);

    static int Main()
    {
        int[] a = { 3, 1, 2, 5, 4 };

        // Each lambda makes its own span of the array that it captured, so it borrows the array and no span.
        Func<int, int> find = v => a.AsSpan(1).IndexOf(v);
        Console.WriteLine($"{find(5)} {find(3)} {Apply(find, 1)}");

        Action<int> fill = v => a.AsSpan(0, 2).Fill(v);
        fill(9);
        fill(8);
        Console.WriteLine($"{a[0]}{a[1]}{a[2]}{a[3]}{a[4]}");

        // Two shared loans.
        ReadOnlySpan<int> read = a;
        Func<int> last = () => a[4];
        Console.WriteLine(last() + read[0] + last());

        // The span ends before the lambda is used, and the other way round.
        Span<int> span = a.AsSpan(3);
        span[0] = 7;
        Action change = () => a[4]++;
        change();
        change();
        span = a;
        span[1]--;
        Console.WriteLine($"{a[0]}{a[1]}{a[2]}{a[3]}{a[4]}");

        // A span of its own elements.
        Func<int, int> sum = n =>
        {
            Span<int> own = stackalloc int[4];
            own.Fill(n);
            own[1] = 0;
            int total = 0;
            foreach (int x in own)
            {
                total += x;
            }

            return total;
        };
        Console.WriteLine(Apply(sum, 3));

        // What the comparison captures is not what is sorted.
        int[] direction = { -1 };
        int calls = 0;
        a.AsSpan(1).Sort((x, y) =>
        {
            calls++;
            return direction[0] * x.CompareTo(y);
        });
        Console.WriteLine($"{a[0]}{a[1]}{a[2]}{a[3]}{a[4]} {calls}");

        Func<string, bool> has = text => text.AsSpan(1).Contains('b');
        Console.WriteLine($"{(has("abc") ? 1 : 0)}{(has("bac") ? 1 : 0)}");
        return 0;
    }
}

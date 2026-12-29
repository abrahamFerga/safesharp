using System;

static class Program
{
    static int Say(int n)
    {
        Console.WriteLine(n);
        return n;
    }

    static int Main()
    {
        int[] a = { 1, 2, 3 };
        Span<int> s = a;

        // The indexer is a method that gives the address, so the second target fails before anything of the value.
        (s[Say(0)], s[Say(3)]) = (Say(10), Say(11));
        return a[0];
    }
}

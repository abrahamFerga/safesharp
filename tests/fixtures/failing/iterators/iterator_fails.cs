using System;
using System.Collections.Generic;

// The failure is in the second round, after the first one had its effects.
internal static class Program
{
    private static IEnumerable<int> Quotients(int[] divisors)
    {
        foreach (int divisor in divisors)
        {
            yield return 100 / divisor;
        }
    }

    private static void Main()
    {
        foreach (int quotient in Quotients(new int[] { 5, 0, 2 }))
        {
            Console.WriteLine(quotient);
        }
    }
}

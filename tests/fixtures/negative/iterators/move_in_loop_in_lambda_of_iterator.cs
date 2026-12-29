using System;
using System.Collections.Generic;

internal sealed class Box
{
    public int Value = 1;
}

internal static class Program
{
    private static int Take(Box box) => box.Value;

    private static IEnumerable<int> One()
    {
        yield return 1;
    }

    private static IEnumerable<int> Outer()
    {
        Func<int> sum = () =>
        {
            var box = new Box();
            int result = 0;
            foreach (int x in One())
            {
                result += Take(box);
            }

            return result;
        };
        yield return sum();
    }

    private static void Main()
    {
        foreach (int x in Outer())
        {
            Console.WriteLine(x);
        }
    }
}

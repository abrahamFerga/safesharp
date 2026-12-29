using System;
using System.Collections.Generic;

static class Program
{
    static void Show(Span<int> p) => Console.WriteLine(p.Length);

    static void Main()
    {
        var list = new List<int[]> { new int[1], new int[2] };
        Span<int> last = default;
        foreach (int[] numbers in list)
        {
            last = numbers;
        }

        Show(last);
    }
}

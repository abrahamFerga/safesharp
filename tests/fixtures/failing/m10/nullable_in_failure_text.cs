using System;

static class Program
{
    static int? Half(int value) => value % 2 == 0 ? value / 2 : null;

    static void Main()
    {
        int? n = null;
        double? d = 1.5;
        Console.WriteLine($"<{n}>");
        throw new InvalidOperationException($"{n}|{Half(8),4}|{Half(3)}|{d:F2}" + Half(6) + n);
    }
}

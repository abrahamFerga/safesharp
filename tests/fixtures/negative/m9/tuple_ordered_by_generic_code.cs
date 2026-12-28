using System;
using System.Collections.Generic;

static class Best
{
    public static T Of<T>(T a, T b) where T : unmanaged, IComparable<T> => a.CompareTo(b) < 0 ? b : a;
}

static class Program
{
    static void Main()
    {
        Console.WriteLine(Best.Of((1, 2), (1, 3)).Item2);
    }
}

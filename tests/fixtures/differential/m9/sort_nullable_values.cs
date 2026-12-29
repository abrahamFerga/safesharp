using System;
using System.Collections.Generic;

struct T : IComparable<T> { public int K; public int I; public T(int k, int i) { K = k; I = i; } public int CompareTo(T o) { Console.Write($"{I}?{o.I} "); return K.CompareTo(o.K); } }

static class Program
{
    static void Main()
    {
        foreach (int count in new int[] { 0, 1, 2, 3, 4, 16, 17, 18, 40 }) { var li = new List<double?>(); var ar = new T?[count]; for (int i = 0; i < count; i++) { li.Add(i % 3 == 0 ? null : i % 3 == 1 ? 0.0 : -0.0); ar[i] = i % 7 == 3 ? null : new T(i * 31 % 11, i); } li.Sort(); Array.Sort(ar); int h = 0; foreach (var d in li) { h = h * 3 + (d is { } x ? (1 / x > 0 ? 1 : 2) : 0); } Console.WriteLine(h); foreach (var a in ar) { Console.Write(a is { } y ? $"{y.I} " : "- "); } Console.WriteLine(); } var numbers = new List<int?> { 3, null, 1, null, 2 };
        numbers.Sort();
        Console.WriteLine($"{numbers.BinarySearch(2)} {numbers.BinarySearch(null)} {numbers.BinarySearch(9)}");
    }
}

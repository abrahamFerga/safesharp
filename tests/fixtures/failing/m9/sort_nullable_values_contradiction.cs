using System;
using System.Collections.Generic;

struct T : IComparable<T> { public int I; public T(int i) { I = i; } public int CompareTo(T o) => -1; }

static class Program
{
    static void Main()
    {
        var list = new List<T?>();
        for (int i = 0; i < 20; i++) { list.Add(new T(i)); } Console.WriteLine(list.Count);
        list.Sort();
        Console.WriteLine("sorted");
    }
}

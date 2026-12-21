using System;

static class Program
{
    static void Fill(ref int[] items, int start) { for (int i = 0; i < items.Length; i++) items[i] = start + i; }
    static int Sum(in int[] items) { int sum = 0; foreach (int item in items) sum += item; return sum; }
    static void Grow(ref int[] items)
    {
        var larger = new int[items.Length * 2];
        for (int i = 0; i < items.Length; i++) larger[i] = items[i];
        items = larger;
    }

    static int Main()
    {
        var items = new int[3];
        Fill(ref items, 5);
        Grow(ref items);
        items[items.Length - 1] = 7;
        int result = Sum(in items) * 10 + items.Length;
        Console.WriteLine(result);
        return result % 100;
    }
}

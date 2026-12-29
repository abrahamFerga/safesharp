using System;
using SafeSharp;

struct Replace : IChange<int[]>
{
    public int Count;

    public void Change(ref int[] numbers)
    {
        Span<int> span = numbers;
        numbers = new int[Count];
        Count = span[0];
    }
}

static class Program
{
    static int Main()
    {
        var numbers = new Locked<int[]>(new int[] { 1, 2 });
        var change = new Replace { Count = 3 };
        numbers.Change(ref change);
        return change.Count;
    }
}

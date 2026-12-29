using System;
using SafeSharp;

static class Program
{
    static int Main()
    {
        var numbers = new Shared<int[]>(new int[] { 1, 2 });
        numbers.Value.AsSpan(1).Fill(3);
        return numbers.Value[0];
    }
}

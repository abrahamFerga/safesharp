using System;

sealed class Pair
{
    public int[] First { get; set; } = new int[] { 1 };
    public int[] Second { get; set; } = new int[] { 2 };
}

static class Program
{
    static int Main()
    {
        var pair = new Pair();
        Span<int> span = pair.First;
        if (span.Length == 1)
        {
            span = pair.Second;
        }
        pair.Second = new int[] { 3 };
        return span[0];
    }
}

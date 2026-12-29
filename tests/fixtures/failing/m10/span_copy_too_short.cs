using System;

static class Program
{
    static void Main()
    {
        int[] data = { 1, 2, 3 };
        Span<int> small = new int[2];
        Console.WriteLine(data.AsSpan().TryCopyTo(small));
        data.AsSpan().CopyTo(small);
        Console.WriteLine(small[0]);
    }
}

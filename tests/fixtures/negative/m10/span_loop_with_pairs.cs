using System;

struct Pair
{
    public int A;
    public void Deconstruct(out int a, out int b) { a = A; b = A; }
}

static class Program
{
    static int Main()
    {
        Span<Pair> span = new Pair[2];
        int sum = 0;
        foreach (var (a, b) in span)
        {
            sum += a + b;
        }
        return sum;
    }
}

using System;

struct Inner : IEquatable<Inner>
{
    public int A;
    public bool Equals(Inner other) => A == other.A;
}

struct Outer
{
    public Inner Inner;
}

static class Program
{
    static int Main()
    {
        Span<Outer> span = new Outer[2];
        return span.IndexOf(new Outer());
    }
}

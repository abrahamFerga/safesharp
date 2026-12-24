using System.Diagnostics.Contracts;

sealed class Square
{
    [Pure]
    public int Area() => 4;
}

static class Program
{
    static int Main() => 0;
}

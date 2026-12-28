static class Program
{
    static bool IsHalf(double[] values) => values is [0.5];

    static int Main() => IsHalf([0.5]) ? 0 : 1;
}

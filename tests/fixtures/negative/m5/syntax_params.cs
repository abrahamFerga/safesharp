static class Program
{
    static int F(params int[] x) { return x.Length; }
    static int Main() { return F(1, 2); }
}

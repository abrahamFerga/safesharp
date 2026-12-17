static class Program
{
    static int Twice(this int x) { return x * 2; }
    static int Main() { return 2.Twice(); }
}

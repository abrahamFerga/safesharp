static class Program
{
    static int Count<T>() where T : struct { return 1; }
    static int Main() { return 0; }
}

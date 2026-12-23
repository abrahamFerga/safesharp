static class Program
{
    static int Count<T>() where T : new() { return 1; }
    static int Main() { return 0; }
}

static class Program
{
    static int Count<T>() where T : System.IDisposable { return 1; }
    static int Main() { return 0; }
}

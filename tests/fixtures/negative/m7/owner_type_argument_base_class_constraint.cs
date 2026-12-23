static class Program
{
    static int Count<T>() where T : System.Exception { return 1; }
    static int Main() { return 0; }
}

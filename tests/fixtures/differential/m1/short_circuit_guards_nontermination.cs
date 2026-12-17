static class Program
{
    static bool Never() { while (true) { } }
    static int Main()
    {
        bool f = false;
        bool t = true;
        if (f && Never()) return 1;
        if (t || Never()) return 7;
        return 2;
    }
}

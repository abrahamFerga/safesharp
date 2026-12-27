using SafeSharp;

static class Program
{
    static void Give(out Option<int> o) { }

    static int Main()
    {
        Give(out var o);
        return o.IsSome ? 1 : 0;
    }
}

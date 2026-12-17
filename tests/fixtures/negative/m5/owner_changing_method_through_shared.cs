sealed class Counter { private int _count; public int Next() { _count++; return _count; } }

static class Program
{
    static int Use(in Counter counter) => counter.Next();

    static int Main()
    {
        var counter = new Counter();
        return Use(in counter);
    }
}

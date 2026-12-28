sealed class Counter
{
    private int _count;

    public int Next => ++_count;
}

static class Program
{
    static int Main()
    {
        var counter = new Counter();
        return counter is { Next: 1 } or { Next: 2 } ? 1 : 0;
    }
}

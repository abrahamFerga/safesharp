sealed class Counter
{
    private int _count;

    public int Next()
    {
        Add();
        return _count;

        void Add() => _count++;
    }
}

static class Program
{
    static int Main() => new Counter().Next();
}

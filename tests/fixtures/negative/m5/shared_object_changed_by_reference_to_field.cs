sealed class Counter
{
    private int _value;
    private static void Increment(ref int target) { target++; }
    public int Next() { Increment(ref _value); return _value; }
    public int Twice() => Next() + Next();
}

static class Program
{
    static int Use(in Counter counter) => counter.Twice();

    static int Main()
    {
        var counter = new Counter();
        return Use(in counter);
    }
}

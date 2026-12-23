sealed class Counter
{
    public int Changes;

    public int Value { get; set { Changes = Changes + 1; } }
}

static class Program
{
    static int Main()
    {
        Counter counter = new Counter();
        counter.Value = 4;
        return counter.Value + counter.Changes;
    }
}

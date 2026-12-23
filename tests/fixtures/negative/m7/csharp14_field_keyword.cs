sealed class Counter
{
    public int Count
    {
        get { return field; }
        set { field = value; }
    }
}

static class Program
{
    static int Main()
    {
        Counter counter = new Counter();
        counter.Count = 3;
        return counter.Count;
    }
}

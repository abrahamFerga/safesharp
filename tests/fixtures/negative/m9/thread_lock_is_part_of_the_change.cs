using SafeSharp;

sealed class Own : IChange<int>
{
    public Locked<int> Lock = new(0);

    public void Change(ref int value)
    {
        Lock = new Locked<int>(value);
    }
}

static class Program
{
    static int Main()
    {
        var own = new Own();
        own.Lock.Change(ref own);
        return 0;
    }
}

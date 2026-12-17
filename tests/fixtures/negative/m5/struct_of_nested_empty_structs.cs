struct Empty { }
struct Pair<T>
    where T : unmanaged
{
    public T A;
    public T B;
}

static class Program
{
    static int Main()
    {
        var x = new Pair<Pair<Pair<Pair<Pair<Pair<Pair<Pair<Pair<Pair<Pair<Empty>>>>>>>>>>>();
        return 0;
    }
}

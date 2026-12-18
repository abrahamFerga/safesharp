struct Pair<T> where T : unmanaged
{
    public T First;
    public T Second;
}

// Without the question mark, no object of such a class could ever be created.
sealed class Chain<T> where T : unmanaged
{
    public T Value;
    public Chain<Pair<T>>? Next;
}

static class Program
{
    static int Main()
    {
        var chain = new Chain<int> { Value = 1 };
        return chain.Value;
    }
}

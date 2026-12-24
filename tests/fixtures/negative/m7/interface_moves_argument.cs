interface IKeeper<T>
{
    void Keep(T item);
}

static class Program
{
    static int Twice<T, TKeeper>(T item, ref TKeeper keeper)
        where TKeeper : IKeeper<T>
    {
        keeper.Keep(item);
        keeper.Keep(item);
        return 0;
    }

    static int Main() => 0;
}

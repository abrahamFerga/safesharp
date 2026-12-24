sealed class Name
{
    public int Length = 3;
}

interface IKeeper<T>
{
    int Keep(T item);
}

sealed class Keeper : IKeeper<Name>
{
    public int Keep(Name item) => item.Length;
}

static class Program
{
    static int Use<T, TKeeper>(T item, ref TKeeper keeper)
        where TKeeper : IKeeper<T> => keeper.Keep(item);

    static int Pass<T, TKeeper>(ref TKeeper keeper)
        where TKeeper : IKeeper<T> => Use<T?, TKeeper>(default, ref keeper);

    static int Main() => 0;
}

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

sealed class Box<T, TKeeper>
    where TKeeper : IKeeper<T>
{
    private readonly TKeeper _keeper;

    public Box(TKeeper keeper)
    {
        _keeper = keeper;
    }

    public int Use(T item) => _keeper.Keep(item);
}

static class Program
{
    static int Main()
    {
        var box = new Box<Name?, Keeper>(new Keeper());
        return box.Use(null);
    }
}

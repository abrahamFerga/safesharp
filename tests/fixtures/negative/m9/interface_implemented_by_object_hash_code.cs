using System.Diagnostics.Contracts;

interface IItem
{
    [Pure]
    int GetHashCode();
}

struct Item : IItem
{
    public int Number;
}

static class Program
{
    static int Get<T>(in T item) where T : IItem => item.GetHashCode();

    static int Main()
    {
        var item = new Item { Number = 1 };
        return Get(in item);
    }
}

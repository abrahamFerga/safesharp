using System.Diagnostics.Contracts;

interface IItem
{
    [Pure]
    string? ToString();
}

struct Item : IItem
{
    public int Number;
}

static class Program
{
    static int Get<T>(in T item) where T : IItem => item.ToString() == null ? 1 : 0;

    static int Main()
    {
        var item = new Item { Number = 1 };
        return Get(in item);
    }
}

sealed class Item
{
    public int Value;
    public Item(int value) { Value = value; }
}

static class Program
{
    static bool Use<T>(T value) => value is Item;

    static int Main()
    {
        Use(1);
        return 0;
    }
}

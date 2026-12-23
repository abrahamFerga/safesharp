sealed class Item
{
    public int Value;
    public Item(int value) { Value = value; }
}

static class Program
{
    static T Use<T>(Item value) => (T)(object)value;

    static int Main()
    {
        return 0;
    }
}

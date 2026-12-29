using SafeSharp;

sealed class Item
{
    public int Number;
}

record struct Entry(Shared<Item>? Item, int Number);

static class Program
{
    static int Main()
    {
        var entry = new Entry(null, 1);
        if (entry == new Entry(null, 1))
        {
            return 1;
        }

        return 0;
    }
}

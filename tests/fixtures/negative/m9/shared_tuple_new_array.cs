using SafeSharp;

sealed class Item
{
    public int Number;
}

static class Program
{
    static int Main()
    {
        var items = new (Shared<Item>, int)[3];
        return items.Length;
    }
}

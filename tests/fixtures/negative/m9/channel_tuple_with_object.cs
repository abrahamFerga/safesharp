using SafeSharp;

sealed class Item
{
    public int Number;
}

static class Program
{
    static int Main()
    {
        var pairs = new Channel<(Item, int)>(1);
        pairs.Send((new Item(), 1));

        return 0;
    }
}

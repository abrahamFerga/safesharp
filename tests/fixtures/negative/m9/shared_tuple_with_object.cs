using SafeSharp;

sealed class Item
{
    public int Number;
}

static class Program
{
    static int Main()
    {
        var pair = new Shared<(Item, int)>((new Item(), 1));
        return pair.Value.Item2;
    }
}

using SafeSharp;

sealed class Item
{
    public int Number;
}

static class Program
{
    static int Main()
    {
        var item = new Shared<Item>(new Item());
        var first = (item, 1);
        var second = (item, 1);
        if (first == second)
        {
            return 1;
        }

        return 0;
    }
}

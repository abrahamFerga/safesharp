using SafeSharp;

sealed class Item
{
    public int Number;
}

static class Program
{
    static int Main()
    {
        (Shared<Item>, int) pair = (null, 1);
        return pair.Item2;
    }
}

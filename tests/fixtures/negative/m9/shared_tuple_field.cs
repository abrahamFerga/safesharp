using SafeSharp;

sealed class Item
{
    public int Number;
}

sealed class Holder
{
    public (Shared<Item>, int) Pair;
}

static class Program
{
    static int Main()
    {
        return new Holder().Pair.Item2;
    }
}

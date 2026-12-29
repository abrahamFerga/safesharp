using SafeSharp;

sealed class Item
{
    public int Number;
}

static class Program
{
    static int Main()
    {
        var pair = (new Locked<int>(1), 2);
        return pair.Item2;
    }
}

sealed class Item
{
    public int Value;
    public Item(int value) { Value = value; }
}

sealed class Cell<T>
{
    public T Value;
    public Cell(T value) { Value = value; }
}

static class Program
{
    static Cell<Item> Make() => new Cell<Item?>(null);

    static int Main()
    {
        Make();
        return 0;
    }
}

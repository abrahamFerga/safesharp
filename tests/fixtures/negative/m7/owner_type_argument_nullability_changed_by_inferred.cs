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
    static void Exchange<T>(Cell<T> a, Cell<T> b) { }

    static int Main()
    {
        Exchange(new Cell<Item>(new Item(1)), new Cell<Item?>(null));
        return 0;
    }
}

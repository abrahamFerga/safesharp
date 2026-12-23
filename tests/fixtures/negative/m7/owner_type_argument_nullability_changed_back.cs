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


    static int Main()
    {
        Cell<Item?> maybe = new Cell<Item?>(null);
        Cell<Item> full = maybe;
        full.Value.Value = 1;
        return 0;
    }
}

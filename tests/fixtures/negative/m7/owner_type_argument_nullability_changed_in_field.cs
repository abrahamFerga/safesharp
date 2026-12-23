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

sealed class Holder
{
    public Cell<Item?> Cell = new Cell<Item>(new Item(1));
}

static class Program
{


    static int Main()
    {
        new Holder().Cell.Value = null;
        return 0;
    }
}

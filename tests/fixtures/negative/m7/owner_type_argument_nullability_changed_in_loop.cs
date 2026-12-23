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
        var cells = new Cell<Item?>?[1];
        foreach (Cell<Item>? cell in cells)
        {
        }
        return 0;
    }
}

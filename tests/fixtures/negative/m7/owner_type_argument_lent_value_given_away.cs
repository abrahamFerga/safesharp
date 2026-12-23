sealed class Item
{
    public int Value;
    public Item(int value) { Value = value; }
}

sealed class Box<T>
{
    private T _value;
    public Box(T value) { _value = value; }
    public T Look() => _value;
}

static class Program
{
    static void Drop(Item item) { }

    static int Main()
    {
        var box = new Box<Item>(new Item(1));
        Drop(box.Look());
        return 0;
    }
}

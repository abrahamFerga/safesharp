sealed class Item
{
    public int Value;
    public Item(int value) { Value = value; }
}

sealed class Box<T>
{
    private T? _value;
    public Box(T value) { _value = value; }
    public T? Look() => _value;
    public void Set(T value) { _value = value; }
    public void Clear() { _value = default; }
}

static class Program
{
    static Item ClearAndMake(ref Box<Item> box)
    {
        box.Clear();
        return new Item(2);
    }

    static int Main()
    {
        var box = new Box<Item>(new Item(1));
        box.Set(ClearAndMake(ref box));
        var value = box.Look();
        return value == null ? 0 : value.Value + 3;
    }
}

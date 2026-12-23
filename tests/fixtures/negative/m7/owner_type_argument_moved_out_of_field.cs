sealed class Item
{
    public int Value;
    public Item(int value) { Value = value; }
}

sealed class Box<T>
{
    private T _value;
    public Box(T value) { _value = value; }
    public void MoveTo(Box<T> other)
    {
        other._value = _value;
    }
}

static class Program
{


    static int Main()
    {
        new Box<int>(1).MoveTo(new Box<int>(2));
        return 0;
    }
}

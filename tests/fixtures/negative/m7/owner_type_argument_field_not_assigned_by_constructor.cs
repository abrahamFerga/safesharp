sealed class Box<T>
{
    private T _value;
    public Box(T value, bool isUsed)
    {
        if (isUsed)
        {
            _value = value;
        }
    }

    public ref T Slot() => ref _value;
}

static class Program
{


    static int Main()
    {
        new Box<int>(1, true).Slot() = 2;
        return 0;
    }
}

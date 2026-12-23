sealed class Box<T>
{
    private T _value;
    public ref T Slot() => ref _value;
}

static class Program
{


    static int Main()
    {
        new Box<int>().Slot() = 1;
        return 0;
    }
}

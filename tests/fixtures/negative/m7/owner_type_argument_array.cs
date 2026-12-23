sealed class Box<T>
{
    public T Value;
    public Box(T value) { Value = value; }
}

static class Program
{


    static int Main()
    {
        var box = new Box<int[]>(new int[1]);
        return 0;
    }
}

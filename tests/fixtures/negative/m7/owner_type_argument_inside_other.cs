using System.Collections.Generic;
sealed class Box<T>
{
    public T Value;
    public Box(T value) { Value = value; }
}

static class Program
{
    static void Use(Box<Box<string>> box) { }

    static int Main()
    {
        return 0;
    }
}

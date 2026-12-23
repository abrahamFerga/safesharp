using System.Collections.Generic;
sealed class Box<T>
{
    public T Value;
    public Box(T value) { Value = value; }
}

static class Program
{
    static T Same<T>(T value) => value;

    static int Main()
    {
        Same(new List<int>());
        return 0;
    }
}

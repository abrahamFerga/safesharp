interface IAdder<T>
{
    int Add(ref T other);
}

static class Program
{
    static int Use<T>(ref T shape)
        where T : IAdder<T> => shape.Add(ref shape);

    static int Main() => 0;
}

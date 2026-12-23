static class Program
{
    static int Length<T>(int n)
    {
        var items = new T[n];
        return items.Length;
    }

    static int Main() { return Length<int>(3); }
}

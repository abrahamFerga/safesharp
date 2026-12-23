sealed class Grid<T>
{
    // The arrays inside a type argument count as well.
    public Grid<T?[]?[]>?[]?[]?[]? Five;
    public Grid<T?[]?[]?[]>?[]?[]?[]? Six;
}

static class Program
{
    static int Main() => new Grid<int>().Five == null ? 1 : 0;
}

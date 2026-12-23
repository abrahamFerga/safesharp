sealed class Pair<T>
{
    private T _first;
    private T _second;
    public Pair(T first) { _first = first; }
    public T First => _first;
    public T Second => _second;
}

static class Program
{
    static int Main() { return new Pair<int>(1).Second; }
}

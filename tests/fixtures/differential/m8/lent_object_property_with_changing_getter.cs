sealed class Cell
{
    private int _v;
    public int Reads;
    public int P { get { Reads++; return _v; } set { } }
}

sealed class Shelf
{
    public Cell C = new Cell();
    public Cell Get() => C;
}

static class Program
{
    static int Main()
    {
        var s = new Shelf();
        s.Get().P++;
        return s.C.Reads;
    }
}

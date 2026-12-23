struct Pair<T> { public int A; }

static class Program
{


    static int Main()
    {
        var pair = new Pair<int>();
        pair.A = 1;
        return 0;
    }
}

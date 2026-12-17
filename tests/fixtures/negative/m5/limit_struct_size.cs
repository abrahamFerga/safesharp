struct Pair<T> where T : unmanaged { public T A; public T B; }
static class Program
{
    static int Main()
    {
        Pair<Pair<Pair<Pair<Pair<Pair<Pair<Pair<Pair<Pair<Pair<int>>>>>>>>>>> p = default;
        return p.A.A.A.A.A.A.A.A.A.A.A;
    }
}

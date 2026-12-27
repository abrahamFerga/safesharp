using SafeSharp;

static class Program
{
    static bool IsThere<T>(in Option<T> option) => option.IsSome;

    static int Main()
    {
        Option<int> option = new None();
        return IsThere(in option) ? 1 : 0;
    }
}

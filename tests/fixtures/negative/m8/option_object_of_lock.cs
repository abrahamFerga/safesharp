using SafeSharp;

static class Program
{
    static int Main()
    {
        Option<Locked<int>> option = new None();
        return option.IsSome ? 1 : 0;
    }
}

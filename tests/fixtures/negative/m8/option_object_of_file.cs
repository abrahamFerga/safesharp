using SafeSharp;

static class Program
{
    static int Main()
    {
        Option<FileReader> option = new None();
        return option.IsSome ? 1 : 0;
    }
}

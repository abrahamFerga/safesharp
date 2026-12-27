using SafeSharp;

interface INamed { int Id(); }

static class Program
{
    static int Main()
    {
        Option<INamed> option = new None();
        return option.IsSome ? 1 : 0;
    }
}

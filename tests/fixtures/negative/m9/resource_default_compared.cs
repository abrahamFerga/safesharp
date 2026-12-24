using SafeSharp;

static class Program
{
    static int Main()
    {
        return default(FileReader) is null ? 1 : 0;
    }
}

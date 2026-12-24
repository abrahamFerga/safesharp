using SafeSharp;

static class Program
{
    static int Main()
    {
        return (Pick() ? Open(false) : Open(true)) == null ? 1 : 0;
    }

    static bool Pick() => true;

    static FileReader? Open(bool first) => FileReader.Open(first ? "a" : "b", out _);
}

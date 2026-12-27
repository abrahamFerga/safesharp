using SafeSharp;

static class Program
{
    static int Main()
    {
        var ok = new Ok<string>();
        return ok.Value.Length;
    }
}

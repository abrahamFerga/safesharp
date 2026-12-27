using SafeSharp;

static class Program
{
    static int Main()
    {
        Result<string?, int> r = new Ok<string?>(null);
        return r is Ok<string> ok ? ok.Value.Length : 0;
    }
}

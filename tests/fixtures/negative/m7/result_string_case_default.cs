using SafeSharp;

static class Program
{
    static int Main()
    {
        Err<string> error = default;
        return error.Error.Length;
    }
}

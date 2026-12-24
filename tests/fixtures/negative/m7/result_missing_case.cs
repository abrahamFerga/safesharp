using SafeSharp;

static class Program
{
    static int F(Result<int, bool> r) => r switch { Ok<int> ok => ok.Value };

    static int Main() { return 0; }
}

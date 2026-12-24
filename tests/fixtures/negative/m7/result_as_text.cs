using SafeSharp;

static class Program
{
    static string? F(Result<int, bool> r) => r.ToString();

    static int Main() { return 0; }
}

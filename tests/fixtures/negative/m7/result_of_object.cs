using SafeSharp;

static class Program
{
    static Result<FileReader, int> F() => new Err<int>(1);

    static int Main() { return 0; }
}

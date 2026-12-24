namespace SafeSharp;

class Result<T> { public int X; }

static class Program
{
    static int Main() { return new Result<int>().X; }
}

using SafeSharp;

static class Program
{
    static Result<Connection, int> Connect() => new Err<int>(1);

    static int Main()
    {
        return Connect().IsOk ? 1 : 0;
    }
}

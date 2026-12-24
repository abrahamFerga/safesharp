union Maybe<T>(T, bool);

static class Program
{
    static int Main()
    {
        Maybe<string> m = true;
        return 0;
    }
}

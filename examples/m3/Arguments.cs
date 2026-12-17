static class Program
{
    static void Increment(scoped ref int value) { value = value + 1; }
    static int Read(scoped in int value) { return value; }
    static int Main()
    {
        int x = 41;
        Increment(ref x);
        return Read(in x);
    }
}

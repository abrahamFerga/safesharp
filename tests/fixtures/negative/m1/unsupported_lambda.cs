static class Program
{
    // no helpers
    static int Main()
    {
        var f = () => 42;
        return f();
    }
}

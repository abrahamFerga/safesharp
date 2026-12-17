sealed class Box { public int Value; }
static class Program
{
    static int Main()
    {
        return new Box().Value;
    }
}

sealed class Box { public int Value; }
static class Program
{
    static int Main()
    {
        var a = new Box();
        return a.GetHashCode();
    }
}

sealed class Box { public int Value; }
static class Program
{
    static Box F() { return new Box(); }
    static int Main()
    {
        return F().Value;
    }
}

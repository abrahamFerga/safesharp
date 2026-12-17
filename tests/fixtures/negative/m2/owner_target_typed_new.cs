sealed class Box { public int Value; }
static class Program
{
    static int Main()
    {
        Box a = new();
        return a.Value;
    }
}

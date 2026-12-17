sealed class Box { public int Value; }
static class Program
{
    static int Main()
    {
        var a = new Box();
        (a).Value = 6;
        ((a)).Value = (a).Value * 7;
        return (a).Value;
    }
}

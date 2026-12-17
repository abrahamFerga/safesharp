sealed class Box { public int Value; public int Read() => Value; }

static class Program
{
    static int Take(Box box) => box.Value;

    static int Main()
    {
        var a = new Box();
        int n = Take(a);
        return n + a.Read();
    }
}

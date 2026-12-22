sealed class Box { public int Value; }

static class Program
{
    static Box Take(ref Box box) { return box; }

    static int Main()
    {
        var a = new Box();
        return Take(ref a).Value;
    }
}

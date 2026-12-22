sealed class Box { public int Value; }

static class Program
{
    static int Take(ref Box box) { var taken = box; return taken.Value; }

    static int Main()
    {
        var a = new Box();
        return Take(ref a);
    }
}

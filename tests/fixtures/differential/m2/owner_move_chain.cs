sealed class Box { public int Value; }

static class Program
{
    static int Take(Box box) { return box.Value; }
    static Box Pass(Box box) { return box; }
    static Box Make(int value) { var box = new Box(); box.Value = value; return box; }

    static int Main()
    {
        var a = new Box();
        a.Value = 41;
        var b = a;
        var c = b;
        c.Value = c.Value + 1;
        return c.Value;
    }
}

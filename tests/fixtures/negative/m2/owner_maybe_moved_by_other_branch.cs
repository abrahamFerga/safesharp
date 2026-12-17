sealed class Box { public int Value; }

static class Program
{
    static int Take(Box box) { return box.Value; }
    static Box Pass(Box box) { return box; }
    static Box Make(int value) { var box = new Box(); box.Value = value; return box; }

    static int Main()
    {
        var a = Make(3);
        int r = 0;
        if (a.Value > 1) { r = 1; } else { var b = a; r = b.Value; }
        return Take(a);
    }
}

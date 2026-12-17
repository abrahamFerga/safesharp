sealed class Box { public int Value; }

static class Program
{
    static int Take(Box box) { return box.Value; }
    static Box Pass(Box box) { return box; }
    static Box Make(int value) { var box = new Box(); box.Value = value; return box; }

    static int Main()
    {
        Box a;
        Box b;
        int i = 0;
        if (i == 0) { a = Make(20); } else { a = Make(30); }
        if (i == 0) { b = Make(1); i = b.Value; }
        return a.Value + i;
    }
}

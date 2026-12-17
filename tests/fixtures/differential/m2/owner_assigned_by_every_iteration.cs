sealed class Box { public int Value; }

static class Program
{
    static int Take(Box box) { return box.Value; }
    static Box Pass(Box box) { return box; }
    static Box Make(int value) { var box = new Box(); box.Value = value; return box; }

    static int Main()
    {
        Box a;
        int i = 0;
        while (true)
        {
            a = Make(i);
            i = i + 1;
            if (i == 3) return a.Value;
        }
    }
}

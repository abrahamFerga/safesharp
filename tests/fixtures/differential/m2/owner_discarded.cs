sealed class Box { public int Value; }

static class Program
{
    static int Take(Box box) { return box.Value; }
    static Box Pass(Box box) { return box; }
    static Box Make(int value) { var box = new Box(); box.Value = value; return box; }

    static int Main()
    {
        Make(1);
        new Box();
        int i = 0;
        while (i < 7) { Pass(Make(i)); i = i + 1; }
        return i;
    }
}

sealed class Box { public int Value; }

static class Program
{
    static int Take(Box box) { return box.Value; }
    static Box Pass(Box box) { return box; }
    static Box Make(int value) { var box = new Box(); box.Value = value; return box; }

    static int Main()
    {
        var a = new Box();
        while (a.Value < 10)
        {
            int next = a.Value + 1;
            a = Pass(a);
            a.Value = next;
        }
        return a.Value;
    }
}

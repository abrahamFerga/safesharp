sealed class Box { public int Value; public bool Flag; }

static class Program
{
    static int Pack(int a, int b, int c) { return a * 100 + b * 10 + c; }

    static int Main()
    {
        var a = new Box();
        a.Value = 1;
        if (Pack(a.Value, a.Value = 2, a.Value) != 122) return 1;
        int x = a.Value + (a.Value = 5) * a.Value;
        if (x != 27) return 2;
        int y = a.Value = a.Value + 1;
        if (y != 6 || a.Value != 6) return 3;
        a.Flag = a.Value == 6 && (a.Value = 9) == 9;
        if (!a.Flag || a.Value != 9) return 4;
        if ((a.Flag = false) || a.Flag) return 5;
        return 0;
    }
}

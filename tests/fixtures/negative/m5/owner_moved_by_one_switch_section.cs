sealed class Box { public int Value; }

static class Program
{
    static int Take(Box box) => box.Value;

    static int Main()
    {
        var a = new Box();
        int n = a.Value;
        switch (n)
        {
            case 0: n = Take(a); break;
            case 1: n = 2; break;
        }

        return a.Value + n;
    }
}

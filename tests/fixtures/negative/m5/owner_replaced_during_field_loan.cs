sealed class Box { public int Value; }

static class Program
{
    static int Main()
    {
        var a = new Box();
        ref int r = ref a.Value;
        a = new Box();
        r = 1;
        return a.Value;
    }
}

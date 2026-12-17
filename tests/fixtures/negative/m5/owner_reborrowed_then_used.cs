sealed class Box { public int Value; }

static class Program
{
    static int Main()
    {
        var a = new Box();
        ref Box r = ref a;
        ref int q = ref r.Value;
        r.Value = 2;
        q = 1;
        return a.Value;
    }
}

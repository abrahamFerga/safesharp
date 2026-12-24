sealed class O { public string S = "a"; }

static class Program
{
    static int Take(O o) => 1;

    static int Main()
    {
        var o = new O();
        int n = Take(o);
        return n + o.S switch { _ => 3 };
    }
}

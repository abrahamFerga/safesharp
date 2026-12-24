sealed class O { public string S = "a"; }

static class Program
{
    static O? Find() => null;

    static int Main()
    {
        O? o = Find();
        return o.S is null or not null ? 1 : 2;
    }
}

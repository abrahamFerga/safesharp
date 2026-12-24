using System.Collections.Generic;

sealed class C
{
    public KeyValuePair<string, int> P;
}

static class Program
{
    static int Main() => new C().P.Value;
}

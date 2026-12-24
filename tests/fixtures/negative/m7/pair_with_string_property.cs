using System.Collections.Generic;

sealed class C
{
    public KeyValuePair<int, string> P { get; set; }
}

static class Program
{
    static int Main() => new C().P.Key;
}

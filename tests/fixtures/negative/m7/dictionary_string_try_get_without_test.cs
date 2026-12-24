using System.Collections.Generic;

static class Program
{
    static int Main()
    {
        var d = new Dictionary<int, string>(); d.TryGetValue(1, out var s); int n = s.Length;
        return 0;
    }
}

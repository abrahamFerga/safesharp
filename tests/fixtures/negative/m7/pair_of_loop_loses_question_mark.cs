using System.Collections.Generic;

static class Program
{
    static int Main()
    {
        var d = new Dictionary<int, string?> { [1] = null };
        foreach (KeyValuePair<int, string> p in d)
        {
            return p.Value.Length;
        }
        return 0;
    }
}

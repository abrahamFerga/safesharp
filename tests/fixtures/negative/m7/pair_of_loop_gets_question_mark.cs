using System.Collections.Generic;

static class Program
{
    static int Main()
    {
        var d = new Dictionary<string, string> { ["a"] = "b" };
        foreach (KeyValuePair<string, string?> p in d)
        {
            return p.Key.Length;
        }
        return 0;
    }
}

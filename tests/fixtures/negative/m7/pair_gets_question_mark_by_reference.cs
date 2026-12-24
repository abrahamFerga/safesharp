using System.Collections.Generic;

static class Program
{
    static void Change(ref KeyValuePair<string?, int> p) => p = new KeyValuePair<string?, int>(null, 2);

    static int Main()
    {
        var p = new KeyValuePair<string, int>("a", 1);
        Change(ref p);
        return p.Key.Length;
    }
}

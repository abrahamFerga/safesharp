using System.Collections.Generic;

static class Program
{
    static void Create(out KeyValuePair<string?, int> p) => p = new KeyValuePair<string?, int>(null, 2);

    static int Main()
    {
        KeyValuePair<string, int> p;
        Create(out p);
        return p.Key.Length;
    }
}

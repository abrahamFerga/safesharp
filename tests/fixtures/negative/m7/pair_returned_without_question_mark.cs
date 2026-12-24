using System.Collections.Generic;

static class Program
{
    static KeyValuePair<string, int> Find()
    {
        var p = new KeyValuePair<string?, int>(null, 1);
        return p;
    }

    static int Main()
    {
        return Find().Value;
    }
}

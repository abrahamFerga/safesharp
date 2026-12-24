using System.Collections.Generic;

static class Program
{
    static int Main()
    {
        var p = new KeyValuePair<string?, int>(null, 1);
        var q = (KeyValuePair<string, int>)p;
        return q.Value;
    }
}

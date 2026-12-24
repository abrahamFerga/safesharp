using System.Collections.Generic;

static class Program
{
    static int Main()
    {
        var p = new KeyValuePair<string?, int>(null, 1);
        KeyValuePair<string, int> q = p;
        return q.Value;
    }
}

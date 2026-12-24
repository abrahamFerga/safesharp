using System.Collections.Generic;

static class Program
{
    static int Main()
    {
        var l = new List<string?> { null }; foreach (string s in l) { }
        return 0;
    }
}

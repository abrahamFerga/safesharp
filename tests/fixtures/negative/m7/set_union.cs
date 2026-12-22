using System;
using System.Collections.Generic;

static class Program
{
    static void Main()
    {
        var set = new HashSet<int> { 1 };
        set.UnionWith(new HashSet<int> { 2 });
    }
}

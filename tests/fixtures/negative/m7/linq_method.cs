using System.Collections.Generic;
using System.Linq;

static class Program
{
    static int Main()
    {
        var list = new List<int>();
        return list.Count(x => x > 1);
    }
}

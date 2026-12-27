using System.Collections.Generic;

static class Program
{
    static int Main()
    {
        var map = new Dictionary<int, int>();
        return map.GetValueOrDefault(1);
    }
}

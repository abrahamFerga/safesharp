using System.Collections.Generic;

static class Program
{
    static int Use<T>(in List<T> values) => values.Count;

    static int Main()
    {
        return 0;
    }
}

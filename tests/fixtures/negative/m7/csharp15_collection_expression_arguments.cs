using System.Collections.Generic;

static class Program
{
    static int Main()
    {
        List<int> values = [with(capacity: 4), 1, 2];
        return values.Count;
    }
}

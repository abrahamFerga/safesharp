using System.Collections.Generic;

static class Program
{
    static int Main()
    {
        var list = new List<int> { 1, 2 };
        var other = new List<int>();
        foreach (int item in list)
        {
            other = list;
            break;
        }

        return other.Count;
    }
}

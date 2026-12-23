using System.Collections.Generic;

static class Program
{
    static int Replace(ref List<int> list)
    {
        list = new List<int> { 1 };
        return 2;
    }

    static int Main()
    {
        var list = new List<int> { 7, 8, 9 };
        list[1] = Replace(ref list);
        return list[0];
    }
}

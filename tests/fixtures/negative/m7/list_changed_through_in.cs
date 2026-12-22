using System;
using System.Collections.Generic;

static class Program
{
    static void Fill(in List<int> list) => list.Add(1);

    static void Main()
    {
        var list = new List<int>();
        Fill(in list);
    }
}

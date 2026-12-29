using System;
using System.Collections.Generic;

sealed class Box
{
    public int Value;
}

static class Program
{
    static int Compare(Box a, Box b) => a.Value - b.Value;

    static void Main()
    {
        var list = new List<Box>();
        list.Sort(Compare);
    }
}

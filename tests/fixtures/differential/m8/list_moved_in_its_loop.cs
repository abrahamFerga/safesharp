using System;
using System.Collections.Generic;

static class Program
{
    static void Main()
    {
        var list = new List<int> { 1, 2 };
        foreach (int item in list)
        {
            var other = list;
            break;
        }
    }
}

using System;
using System.Collections.Generic;

static class Program
{
    static void Main()
    {
        var list = new List<int> { 1, 2, 3 };
        list.RemoveRange(0, -1);
    }
}

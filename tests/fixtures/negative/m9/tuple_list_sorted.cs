using System;
using System.Collections.Generic;

static class Program
{
    static void Main()
    {
        var list = new List<(int, int)> { (2, 1), (1, 2) };
        list.Sort();
        Console.WriteLine(list[0].Item1);
    }
}

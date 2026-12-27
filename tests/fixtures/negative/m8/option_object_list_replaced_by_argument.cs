using System.Collections.Generic;
using SafeSharp;

static class Program
{
    static int Clear(ref Option<List<int>> option) { option = new None(); return 7; }

    static int Main()
    {
        Option<List<int>> option = new Some<List<int>>(new List<int>());
        if (option is Some<List<int>> some) { some.Value.Add(Clear(ref option)); }
        return option.IsSome ? 1 : 0;
    }
}

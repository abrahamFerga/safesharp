using System;

static class Program
{
    static int Main()
    {
        var list = new System.Collections.Generic.List<int> { 1 };
        return System.Runtime.InteropServices.CollectionsMarshal.AsSpan(list).Length;
    }
}

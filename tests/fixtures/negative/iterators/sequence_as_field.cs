using System;
using System.Collections;
using System.Collections.Generic;

internal sealed class Holder { public IEnumerable<int>? Items; }
internal static class Program
{

    private static void Main()
    {
        Console.WriteLine(new Holder().Items is null);
    }
}

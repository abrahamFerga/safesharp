using System;
using System.Collections;
using System.Collections.Generic;

internal interface IThing { }
internal sealed class Thing : IThing { }
internal static class Program
{
    private static void Show(IEnumerable<IThing> things)
    {
    }

    private static void Main()
    {
        var list = new List<Thing>();
        Show(list);
    }
}

using System;
using System.Collections;
using System.Collections.Generic;

internal sealed class Steps
{
    private int _step;
    public int Current => _step;
    public bool MoveNext() => ++_step < 4;
}

internal sealed class Stairs
{
    private readonly Steps _steps = new Steps();
    public Steps GetEnumerator() => _steps;
}

internal static class Program
{
    private static void Main()
    {
        var stairs = new Stairs();
        foreach (int step in stairs)
        {
            Console.WriteLine(step);
        }
    }
}

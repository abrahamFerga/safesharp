using System;
using System.Collections;
using System.Collections.Generic;

internal sealed class Tree
{
    public Tree? Left;
    public int Value;
    public IEnumerable<int> Walk()
    {
        if (Left is not null)
        {
            foreach (int x in Left.Walk())
            {
                yield return x;
            }
        }

        yield return Value;
    }
}
internal static class Program
{

    private static void Main()
    {
        foreach (int x in new Tree().Walk())
        {
            Console.WriteLine(x);
        }
    }
}

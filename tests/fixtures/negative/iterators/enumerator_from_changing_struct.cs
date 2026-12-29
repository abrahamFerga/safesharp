using System;
using System.Collections;
using System.Collections.Generic;

internal struct E { private int _i; public int Current => _i; public bool MoveNext() => ++_i < 3; }
internal struct S { private int _n; public E GetEnumerator() { _n++; return new E(); } }
internal static class Program
{

    private static void Main()
    {
        var s = new S();
        foreach (int x in s)
        {
            Console.WriteLine(x);
        }
    }
}

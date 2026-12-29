using System;
using System.Collections;
using System.Collections.Generic;

internal sealed class Person { public string Name; public int Age; public Person(string name) { Name = name; } }
internal static class Program
{
    private static IEnumerable<int> Bad()
    {
        var a = new Person("a");
        var b = a;
        yield return a.Age;
    }

    private static void Main()
    {
        Console.WriteLine();
    }
}

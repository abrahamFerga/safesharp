using System;
using System.Collections;
using System.Collections.Generic;

internal sealed class Person { public string Name; public int Age; public Person(string name) { Name = name; } }
internal static class Program
{
    private static IEnumerable<Person> Make()
    {
        yield return new Person("a");
    }

    private static void Main()
    {
        var list = new List<Person>();
        foreach (var p in Make())
        {
            list.Add(p);
        }
    }
}

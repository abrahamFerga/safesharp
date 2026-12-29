using System;
using System.Collections;
using System.Collections.Generic;

internal sealed class Person { public string Name; public int Age; public Person(string name) { Name = name; } }
internal static class Program
{
    private static IEnumerable<Person> All(List<Person> list)
    {
        foreach (var p in list)
        {
            yield return p;
        }
    }

    private static void Main()
    {
        var list = new List<Person> { new Person("a") };
        foreach (var p in All(list))
        {
            p.Age = 3;
        }
    }
}

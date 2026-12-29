using System;
using System.Collections.Generic;
using SafeSharp;

sealed class Person : IComparable<Person>
{
    public int Age;

    public int CompareTo(Person? other) => other == null ? 1 : Age.CompareTo(other.Age);
}

static class Program
{
    static int Main()
    {
        var people = new SortedSet<Shared<Person>>();
        Console.WriteLine(people.Count);
        return 0;
    }
}

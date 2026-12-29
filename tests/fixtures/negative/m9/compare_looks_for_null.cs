using System;
using System.Collections.Generic;

sealed class Name : IEquatable<Name>
{
    public int Value;

    public bool Equals(Name? other) => other != null && Value == other.Value;
}

static class Program
{
    static void Main()
    {
        var names = new List<Name> { new Name() };
        Name? name = names.Count > 3 ? new Name() : null;
        Console.WriteLine(names.Contains(name!));
    }
}

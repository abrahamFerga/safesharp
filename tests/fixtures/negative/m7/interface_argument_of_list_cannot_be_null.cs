using System.Collections.Generic;

sealed class Name
{
    public int Length = 3;
}

interface IUser
{
    int Use(in List<Name?> names);
}

sealed class Person : IUser
{
    public int Use(in List<Name> names) => names.Count;
}

static class Program
{
    static int Main() => 0;
}

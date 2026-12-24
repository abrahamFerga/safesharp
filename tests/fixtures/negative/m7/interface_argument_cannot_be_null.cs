sealed class Name
{
    public int Length = 3;
}

interface IUser
{
    int Use(Name? name);
}

sealed class Person : IUser
{
    public int Use(Name name) => name.Length;
}

static class Program
{
    static int Main() => 0;
}

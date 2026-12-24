sealed class Name
{
    public int Length = 3;
}

interface INamed
{
    Name Get();
}

sealed class Person : INamed
{
    private readonly Name _name = new Name();

    public Name Get() => _name;
}

static class Program
{
    static int Main() => 0;
}

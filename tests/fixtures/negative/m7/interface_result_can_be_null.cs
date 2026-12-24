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
    public Name? Get() => null;
}

static class Program
{
    static int Main() => 0;
}

sealed class Name
{
    public int Length = 3;
}

sealed class Person
{
    public Name Name = new Name();
}

interface IUser
{
    void Use(ref Person person);
}

static class Program
{
    static int Use<T>(ref T user, Person person)
        where T : IUser
    {
        ref readonly Name name = ref person.Name;
        user.Use(ref person);
        return name.Length;
    }

    static int Main() => 0;
}

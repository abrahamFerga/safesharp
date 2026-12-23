sealed class Person
{
    public int Age;
    public Person(int age) { Age = age; }
}

static class Program
{
    static T Same<T>(T x) => x;
    static Person? Find(int i) => i > 0 ? new Person(i) : null;

    static int Main()
    {
        var found = Find(1);
        var same = Same(found!);
        return same.Age;
    }
}

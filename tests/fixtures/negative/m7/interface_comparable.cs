sealed class Person : System.IComparable<Person>
{
    public int Age;

    public int CompareTo(Person? other) => 0;
}

static class Program
{
    static int Main() => 0;
}

sealed class Person
{
    public int Age;
    public Person(int age) { Age = age; }
}

sealed class Box<T>
{
    private T _value;
    public Box(T value) { _value = value; }

    public T Give()
    {
        T given = _value;
        return given;
    }
}

static class Program
{
    static int Main() { return new Box<Person>(new Person(1)).Give().Age; }
}

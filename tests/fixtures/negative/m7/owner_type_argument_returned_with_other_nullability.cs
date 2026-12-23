sealed class Person
{
    public int Age;
    public Person(int age) { Age = age; }
}

sealed class Box<T>
{
    private T _value;
    public Box(T value) { _value = value; }
    public T Value => _value;
    public void Set(T value) { _value = value; }
}

static class Program
{
    static Box<Person> Make() { return new Box<Person?>(null); }
    static int Main() { return Make().Value.Age; }
}

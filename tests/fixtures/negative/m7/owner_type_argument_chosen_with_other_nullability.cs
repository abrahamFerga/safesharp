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
    static int Main()
    {
        bool isEmpty = true;
        var box = isEmpty ? new Box<Person?>(null) : new Box<Person>(new Person(1));
        return box.Value == null ? 1 : 0;
    }
}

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
    static void Clear(ref Box<Person?> box) { box.Set(null); }

    static int Main()
    {
        var box = new Box<Person>(new Person(1));
        Clear(ref box);
        return box.Value.Age;
    }
}

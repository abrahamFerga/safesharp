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
        var box = new Box<Person>(new Person(1));
        Box<Person?> other = box;
        other.Set(null);
        return other.Value == null ? 1 : 0;
    }
}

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
    static int Age(in Box<Person> box) => box.Value.Age;

    static int Main()
    {
        var box = new Box<Person?>(null);
        return Age(in box);
    }
}

using System;

sealed class Person
{
    public int Age;
    public Person? Friend;
    public Person(int age) { Age = age; }
}

sealed class Box<T>
{
    private T _value;
    public int Reads;
    public Box(T value) { _value = value; }
    public T Value => _value;
    public T Counted { get { Reads++; return _value; } }
    public void Set(T value) { _value = value; }
}

static class Program
{
    static int AgeIn(in Box<Person> box) => box.Value.Age;

    static Box<Person> Older(Box<Person> box)
    {
        box.Value.Age += 10;
        return box;
    }

    static int Main()
    {
        var box = new Box<Person>(new Person(30));
        box.Value.Age++;
        box.Value.Friend = new Person(5);
        Console.WriteLine(AgeIn(in box));
        box = Older(box);
        int sum = box.Counted.Age + box.Counted.Friend!.Age;
        Console.WriteLine(sum);
        box.Set(new Person(7));
        box.Counted.Age *= 2;
        var nested = new Box<Box<Person>>(box);
        nested.Value.Value.Age++;
        int age = nested.Value.Value.Age + 1;
        nested.Value.Set(new Person(age));
        Console.WriteLine(nested.Value.Value.Age);
        Console.WriteLine(nested.Value.Reads);
        return nested.Value.Value.Age;
    }
}

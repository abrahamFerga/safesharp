using System;
using System.Collections;
using System.Collections.Generic;
using System.Text;

// Objects are lent to the iterator and to the loop. The new ones are freed at the end of the round.
internal delegate bool Test<T>(in T item);

internal delegate TResult Pick<T, TResult>(in T item);

internal sealed class Person
{
    public Person(string name, int age)
    {
        Name = name;
        Age = age;
    }

    public string Name { get; }

    public int Age { get; set; }

    public Person? Next { get; set; }

    public IEnumerable<Person> Chain()
    {
        Person? person = this;
        while (person != null)
        {
            yield return person;
            person = person.Next;
        }
    }
}

internal sealed class Bag<T> : IEnumerable<T>
{
    private readonly List<T> _items = new List<T>();

    public void Add(T item)
    {
        _items.Add(item);
    }

    public IEnumerator<T> GetEnumerator()
    {
        foreach (var item in _items)
        {
            yield return item;
        }
    }

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
}

// An iterator that changes its object, and one that lends a part of it.
internal sealed class Counter
{
    private readonly Person _owner = new Person("owner", 1);

    public int Value { get; set; }

    public IEnumerable<Person> Owner
    {
        get
        {
            yield return _owner;
        }
    }

    public IEnumerable<int> UpTo(int end)
    {
        while (Value < end)
        {
            Value++;
            yield return Value;
        }
    }

    public IEnumerable<int> Twice()
    {
        foreach (int value in UpTo(2))
        {
            yield return value;
        }

        foreach (int value in UpTo(4))
        {
            yield return value * 10;
        }
    }
}

internal static class Program
{
    private static IEnumerable<T> Where<T>(IEnumerable<T> items, Test<T> test)
    {
        foreach (var item in items)
        {
            if (test(in item))
            {
                yield return item;
            }
        }
    }

    private static IEnumerable<TResult> Select<T, TResult>(IEnumerable<T> items, Pick<T, TResult> pick)
    {
        foreach (var item in items)
        {
            yield return pick(in item);
        }
    }

    private static IEnumerable<Person> Make(int count)
    {
        for (int i = 0; i < count; i++)
        {
            var person = new Person("local " + i, i);
            yield return person;
            Console.WriteLine($"still {person.Name}");
            yield return new Person("new " + i, i);
        }
    }

    private static IEnumerable<Person?> Some(Person person)
    {
        yield return person;
        yield return null;
        yield return new Person("last", 3);
    }

    private static IEnumerable<string> Parts(string text)
    {
        var part = new StringBuilder();
        foreach (char c in text)
        {
            if (c == ',')
            {
                yield return part.ToString();
                part.Clear();
                continue;
            }

            part.Append(c);
        }

        yield return part.ToString();
    }

    // The loop gives an object away, which is only possible because it ends then.
    private static Person First(IEnumerable<int> numbers)
    {
        var result = new Person("result", 0);
        foreach (int number in numbers)
        {
            result.Age += number;
            if (number == 2)
            {
                return result;
            }
        }

        return new Person("none", -1);
    }

    private static void Main()
    {
        var people = new List<Person> { new Person("Ann", 30), new Person("Bob", 9), new Person("Cid", 41) };
        foreach (var person in Where(people, (in Person p) => p.Age >= 18))
        {
            Console.WriteLine(person.Name);
        }

        foreach (string text in Select(Where(people, (in Person p) => p.Age < 40), (in Person p) => p.Name + p.Age))
        {
            Console.WriteLine(text);
        }

        foreach (var person in Where(Make(3), (in Person p) => p.Age != 1))
        {
            Console.WriteLine(person.Name);
        }

        foreach (var person in Some(people[0]))
        {
            Console.WriteLine(person == null ? "null" : person.Name);
        }

        foreach (string part in Parts("a,bc,,d"))
        {
            Console.WriteLine($"[{part}]");
        }

        var first = new Person("first", 1) { Next = new Person("second", 2) { Next = new Person("third", 3) } };
        foreach (var person in first.Chain())
        {
            Console.WriteLine(person.Name);
        }

        var bag = new Bag<Person> { new Person("x", 1), new Person("y", 2) };
        foreach (var a in bag)
        {
            foreach (var b in bag)
            {
                Console.WriteLine(a.Name + b.Name);
            }
        }

        var counter = new Counter();
        foreach (int value in counter.Twice())
        {
            Console.WriteLine(value);
        }

        foreach (int value in counter.UpTo(9))
        {
            if (value == 6)
            {
                break;
            }
        }

        Console.WriteLine(counter.Value);
        foreach (var owner in counter.Owner)
        {
            Console.WriteLine(owner.Name);
        }

        Console.WriteLine(First(new int[] { 1, 2, 3 }).Age);
        Console.WriteLine(First(new int[] { 1 }).Name);
    }
}

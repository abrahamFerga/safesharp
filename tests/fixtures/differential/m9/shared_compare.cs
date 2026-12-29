using System;
using System.Collections.Generic;
using SafeSharp;

// The content of a share can have an order, an equality and a hash. A key is a struct or class with a share in it, because .NET compares
// two Shared<T> themselves by their identity.
sealed class Person : IComparable<Person>, IEquatable<Person>
{
    public string Name = "";
    public int Age;

    public int CompareTo(Person? other)
    {
        return other == null ? 1 : Age != other.Age ? Age.CompareTo(other.Age) : string.CompareOrdinal(Name, other.Name);
    }

    public bool Equals(Person? other) => other != null && Name == other.Name && Age == other.Age;

    public override bool Equals(object? other) => other is Person person && Equals(person);

    public override int GetHashCode() => Age;
}

struct Key : IComparable<Key>, IEquatable<Key>
{
    public Shared<Person>? Person;

    public int CompareTo(Key other) => Person == null ? (other.Person == null ? 0 : -1) : other.Person == null ? 1 : Person.Value.CompareTo(other.Person.Value);

    public bool Equals(Key other) => Person == other.Person || (Person != null && other.Person != null && Person.Value.Equals(other.Person.Value));

    public override bool Equals(object? other) => other is Key key && Equals(key);

    public override int GetHashCode() => Person == null ? 0 : Person.Value.GetHashCode();
}

sealed class Entry : IComparable<Entry>, IEquatable<Entry>
{
    public readonly Shared<Person> Person;

    public Entry(Shared<Person> person)
    {
        Person = person;
    }

    public int CompareTo(Entry? other) => other == null ? 1 : Person.Value.CompareTo(other.Person.Value);

    public bool Equals(Entry? other) => other != null && Person.Value.Equals(other.Person.Value);

    public override bool Equals(object? other) => other is Entry entry && Equals(entry);

    public override int GetHashCode() => Person.Value.GetHashCode();
}

static class Program
{
    static Shared<Person> Of(string name, int age) => new Shared<Person>(new Person { Name = name, Age = age });

    static int Main()
    {
        var people = new List<Shared<Person>> { Of("Eve", 41), Of("Bob", 7), Of("Ann", 41), Of("Bob", 7), Of("Dan", 30) };
        Console.WriteLine($"{people[0].Value.CompareTo(people[2].Value)} {people[1].Value.Equals(people[3].Value)} {people[1] == people[3]}");
        people.Sort((a, b) => a.Value.CompareTo(b.Value));
        foreach (var person in people)
        {
            Console.Write($"{person.Value.Name} ");
        }

        Console.WriteLine();
        var set = new SortedSet<Key>();
        var hashes = new HashSet<Key>();
        var counts = new Dictionary<Key, int>();
        var ages = new SortedDictionary<Key, Shared<Person>>();
        var queue = new PriorityQueue<Shared<Person>, Key>();
        var entries = new SortedSet<Entry>();
        foreach (var person in people)
        {
            var key = new Key { Person = person };
            Console.Write($"{set.Add(key)} {hashes.Add(key)} {entries.Add(new Entry(person))} ");
            counts[key] = counts.TryGetValue(key, out int count) ? count + 1 : 1;
            ages[key] = people[0];
            queue.Enqueue(person, key);
        }

        Console.WriteLine($"{set.Count} {hashes.Count} {entries.Count} {set.Add(default)} {hashes.Contains(default)}");
        foreach (var key in set)
        {
            Console.Write(key.Person == null ? "null " : $"{key.Person.Value.Name}{(counts.ContainsKey(key) ? counts[key] : 0)} ");
        }

        Console.WriteLine();
        foreach (var (key, person) in ages)
        {
            Console.Write($"{(key.Person == null ? 0 : key.Person.Value.Age)}={person.Value.Name}{person == people[0]} ");
        }

        Console.WriteLine();
        foreach (var entry in entries)
        {
            Console.Write($"{entry.Person.Value.Name} ");
        }

        Console.WriteLine(entries.Contains(new Entry(Of("Dan", 30))));
        var dan = new Key { Person = Of("Dan", 30) };
        Console.WriteLine($"{set.Remove(dan)} {hashes.Remove(dan)} {ages.Remove(dan)} {counts.Remove(dan)}");
        people.Clear();
        while (queue.TryDequeue(out var first, out var priority))
        {
            Console.Write($"{first.Value.Name}{priority.Person == first} ");
        }

        Console.WriteLine();
        return 0;
    }
}

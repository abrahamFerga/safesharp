using System;
using SafeSharp;

/// <summary>A lock can lead back to the object that it is in. Taking the way back out frees everything, natively as on .NET.</summary>
static class Program
{
    static int Main()
    {
        for (int i = 0; i < 100; i++)
        {
            var parent = new Shared<Person>(new Person("parent"));
            var child = new Shared<Person>(new Person("child"));
            var toChild = new Meet { Other = child };
            var toParent = new Meet { Other = parent };
            parent.Value.Friend.Change(ref toChild);
            child.Value.Friend.Change(ref toParent);
            if (i == 0)
            {
                Console.WriteLine(Name(in parent) + Name(in child));
            }

            var part = new Meet();
            parent.Value.Friend.Change(ref part);
            if (i == 0)
            {
                Console.WriteLine(Name(in parent) + Name(in child));
                Console.WriteLine(part.Other == child);
            }
        }

        return 0;
    }

    static string Name(in Shared<Person> person)
    {
        var ask = new Ask();
        person.Value.Friend.Change(ref ask);
        return ask.Name ?? "nobody ";
    }
}

sealed class Person
{
    public string Name { get; }
    public Locked<Friend> Friend { get; } = new Locked<Friend>(new Friend());

    public Person(string name)
    {
        Name = name;
    }
}

sealed class Friend
{
    public Shared<Person>? Person;
}

/// <summary>Exchanges the friend with the one in it.</summary>
struct Meet : IChange<Friend>
{
    public Shared<Person>? Other;

    public void Change(ref Friend friend)
    {
        var old = friend.Person;
        friend.Person = Other;
        Other = old;
    }
}

struct Ask : IChange<Friend>
{
    public string? Name;

    public void Change(ref Friend friend)
    {
        Name = friend.Person == null ? null : friend.Person.Value.Name + " ";
    }
}

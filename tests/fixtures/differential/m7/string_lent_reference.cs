using System;
using System.Collections.Generic;

sealed class Person
{
    public string Name;
    public Person(string name) { Name = name; }
    public ref readonly string Lend() => ref Name;
    public string Rename(string to) { Name = "was " + to; return to; }
}

sealed class Group
{
    private readonly List<Person> _all = new List<Person>();
    private string _notes = "";
    public void Add(Person person) { _all.Add(person); }
    private void Note(string text) { _notes += text + ";"; }
    public string Visit()
    {
        var first = _all[0];
        Note(first.Name);
        foreach (var person in _all)
        {
            if (person.Name.Length > 2) { Note(person.Name); break; }
        }

        return _notes;
    }
}

static class Program
{
    static int Length(string text) => text.Length;
    static string Pair(string a, string b) => a + "|" + b;
    static string Replace(string a, ref string b) { b = "replaced"; return a; }
    static string Take(string a, Person b) { b.Name = "taken"; return a + b.Name; }

    // The place of each argument has a second name, and the call or a later argument changes it.
    static int Main()
    {
        int n = 7;
        var people = new Dictionary<string, Person>();
        people["k" + n] = new Person("k" + n);
        var found = people["k7"];
        Console.WriteLine(people.Remove(found.Name));
        Console.WriteLine(people.Count);

        var group = new Group();
        group.Add(new Person("anna" + n));
        Console.WriteLine(group.Visit());

        var person = new Person("bert" + n);
        ref readonly string name = ref person.Name;
        Console.WriteLine(person.Rename(name) + person.Name);
        ref readonly string again = ref person.Name;
        Console.WriteLine(Take(again, person));

        string text = "text" + n;
        ref readonly string first = ref text;
        Console.WriteLine(Pair(first, text = "x" + n) + text);
        ref readonly string second = ref text;
        Console.WriteLine(Replace(second, ref text) + text);
        return Length(new Person("temporary" + n).Lend());
    }
}

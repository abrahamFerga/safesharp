using System;

sealed class Person
{
    public readonly string Name;
    public string Title { get; private set; }
    public string Note = "-";
    private string _state;
    public int Age;

    public Person(string name, int age, bool isDoctor)
    {
        if (isDoctor) { Title = "Dr."; } else if (age > 60) Title = "Elder"; else Title = "";
        Name = name;
        Age = age;
        for (int i = 0; i < 2; i++) { _state = "loop"; }
        _state = Name == "Ada" ? Title : "new";
    }

    public void Promote() { Title = "Prof."; _state = "promoted"; }
    public string State => _state;
}

static class Program
{
    static void Show(in Person p) => Console.WriteLine($"[{p.Title}] [{p.Name}] {p.Age} {p.Note} {p.State}");
    static void Rename(ref string text) { text = "renamed"; }

    static int Main()
    {
        var ada = new Person("Ada", 36, true);
        Show(in ada);
        ada.Promote();
        Rename(ref ada.Note);
        Show(in ada);
        var bob = new Person("Bob", 70, false) { Note = "x" };
        Show(in bob);
        Show(new Person("Cy", 5, false));
        bob = ada;
        return bob.Name.Length;
    }

    static void Show(Person p) => Show(in p);
}

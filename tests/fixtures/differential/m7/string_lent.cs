using System;

sealed class Person
{
    public string Name;
    public string? Alias;
    public Person(string name) { Name = name; Alias = null; }

    // The argument can be the field that this changes.
    public string Rename(string to) { Name = to + "!"; return to; }
    public string RenameTwice(string first, string second) { Name = "x"; Name = first; Alias = second; return first + second; }
}

static class Program
{
    static int Length(string text) => text.Length;
    static int LengthOrMinus(string? text) => text is null ? -1 : text.Length;
    static string Same(string text) => text;
    static string? SameOrNull(string? text) => text;
    static char At(string text, int index) => text[index];
    static string Pair(string a, string b) => a + "|" + b;

    // A parameter that changes keeps its own share.
    static string Grow(string text) { text += "+"; text = text + text; return text; }
    static void Clear(ref string text) { text = "cleared"; }
    static string ClearOwn(string text) { Clear(ref text); return text; }

    static string Repeat(string text, int times) => times == 0 ? text : Repeat(text + times, times - 1) + text.Length;
    static string ReplaceWhileRead(string read, ref string changed) { changed = "new"; return read; }
    static string Drop(string name, Person person) => name + person.Name;
    static int Next(ref int n) => n++;
    static string Set(ref string text, string value) { text = value; return value; }

    static int Main()
    {
        int n = 7;
        string a = "text" + n;
        var person = new Person("person" + n);

        a = Same(a);
        a = Pair(a, a);
        Console.WriteLine(a);
        Console.WriteLine(person.Rename(person.Name) + person.Name);
        Console.WriteLine(person.RenameTwice(person.Name, person.Name) + person.Name + person.Alias);
        person.Name = Same(person.Name);
        person.Alias = SameOrNull(person.Alias);
        Console.WriteLine(person.Name + LengthOrMinus(person.Alias) + LengthOrMinus(person.Name) + LengthOrMinus(null) + LengthOrMinus("abc"));

        Console.WriteLine(Grow(a) + a + ClearOwn(a) + a);
        Console.WriteLine(Repeat("r" + n, 3));
        Console.WriteLine(Pair(a, Set(ref a, "set" + n)) + a);
        Console.WriteLine(ReplaceWhileRead(Same(a), ref a) + a);

        string[] all = new string[] { "zero" + n, "one" + n, "two" + n };
        int i = 0;
        Console.WriteLine(Pair(all[Next(ref i)], all[Next(ref i)]) + At(all[i], i) + Length(all[i]));
        Console.WriteLine(Pair(all[i], all[i = 0]) + i);
        all[0] = Same(all[0]);
        all[1] = Pair(all[0], all[1]);
        Console.WriteLine(all[0] + all[1]);

        Console.WriteLine(Drop(person.Name, person));
        Console.WriteLine(Pair("literal", n > 3 ? a : "other") + Length("four") + Pair(n > 9 ? "x" : "y" + n, "z"));
        string? none = n > 9 ? "some" : null;
        Console.WriteLine(LengthOrMinus(none) + LengthOrMinus(none ?? "none" + n) + Length(none ?? a));
        return Length(a) + LengthOrMinus(a);
    }
}

using System;
using System.Collections.Generic;

struct Named
{
    public string? Name;
    public int Number;

    public Named(string? name, int number)
    {
        Name = name;
        Number = number;
    }
}

struct Pair { public Named First; public Named Second; }

readonly struct Code
{
    public Code(int value) { Value = value; }

    public int Value { get; }
}

union Outcome(Named, Code, Pair, bool)
{
    public string Text => this switch
    {
        Named named => $"named {named.Name} {named.Number}",
        Code code => $"code {code.Value}",
        Pair pair => $"pair {pair.First.Name} {pair.Second.Name}",
        bool flag => flag ? "yes" : "no",
    };
}

union Maybe(Named, bool);

sealed class Holder
{
    public Outcome Last = new Code(1);
    public Outcome Kept { get; set; } = new Named("kept", 1);
}

static class Program
{
    static string Make(string start, int number) => start + number;

    static Outcome Parse(int i)
    {
        switch (i % 4)
        {
            case 0: return new Named(Make("n", i), i);
            case 1: return new Code(i);
            case 2:
                var pair = new Pair();
                pair.First = new Named(Make("a", i), 0);
                pair.Second.Name = Make("b", i);
                return pair;
            default: return i > 4;
        }
    }

    static Outcome Pass(Outcome outcome) => outcome;

    static void Replace(ref Outcome outcome)
    {
        if (outcome is Named named)
        {
            named.Name += "!"; // Changes a copy.
            outcome = new Named(named.Name + "?", named.Number + 1);
        }
    }

    static int IsText(in Outcome outcome) => outcome is Named or Pair ? 1 : 0;

    static int Main()
    {
        for (int i = 0; i < 8; i++)
        {
            var outcome = Parse(i);
            var copy = outcome;
            Replace(ref outcome);
            Console.WriteLine($"{copy.Text}, {outcome.Text}, {Pass(outcome).Text}");
        }

        var holder = new Holder();
        for (int i = 0; i < 6; i++)
        {
            holder.Last = Parse(i);
            if (holder.Last is not Named named)
            {
                Console.WriteLine($"other {holder.Last.Text}");
                continue;
            }

            holder.Kept = holder.Last;
            holder.Last = false;
            Console.WriteLine($"{named.Name} {holder.Kept.Text} {holder.Last.Text}");
        }

        string first = "";
        while (Parse(0) is Named next && first.Length < 6)
        {
            first += next.Name;
        }

        Console.WriteLine(first);
        Maybe maybe = new Named(Make("m", 1), 2);
        maybe = maybe is Named found && found.Number == 2 ? new Named(found.Name + found.Name, 3) : false;
        switch (maybe)
        {
            case Named last:
                Console.WriteLine(last.Name ?? "none");
                break;
            case bool:
                Console.WriteLine("nothing");
                break;
        }

        Outcome empty = new Named(null, 0);
        Console.WriteLine($"{empty.Text}. {IsText(in empty)} {IsText(in holder.Last)}");
        return 42;
    }
}

using System;
using System.Collections.Generic;

sealed class Item
{
    public int V { get; set; } = 1;
    public string Name = "item";
    public Item? Next;
    public List<int> Numbers { get; } = new List<int>();
    public List<Item> Parts = new List<Item>();
    private int _calls;

    static void Do(Action a) => a();
    static int Get(Func<int> f) => f();

    // Each initializer names members that the lambda captured from this.
    public void Fill()
    {
        V = 5;
        Do(() =>
        {
            V++;
            Name += "!";
            var other = new Item { V = 40, Name = "other" };
            V += other.V;
            Name += other.Name;
        });
        Do(() => { V++; Next = new Item { V = V * 2, Next = new Item { V = 30, Name = Name } }; });
        Do(() => Numbers.Add(new Item { Parts = new List<Item> { new Item { V = V }, new Item() }, V = 7 }.Parts.Count + V));
        Do(() =>
        {
            Numbers.Add(9);
            var deep = new Item { Next = new Item { V = V + 1, Parts = new List<Item> { new Item { V = 8 }, new Item { Name = "part" } } } };
            Numbers.Add(deep.Next!.V + deep.Next!.Parts.Count);
            Parts.Add(new Item { V = deep.Next!.Parts[0].V, Name = $"{Numbers.Count}" });
        });
        Do(() => { var numbers = new List<int> { V, Numbers.Count, new Item { V = 6 }.V }; Numbers.Add(numbers[0] + numbers[1] + numbers[2]); });
        Func<int, Item> make = v => new Item { V = v, _calls = _calls++ };
        Console.WriteLine(make(3).V + make(4)._calls);
        Console.WriteLine(Get(() => new Item { V = V + 1 }.V + V) + _calls);
    }

    // The lambda uses the whole object here.
    public void Whole() => Do(() => { var other = new Item { V = 77, Name = "whole" }; Print(); other.Print(); V = other.V; });

    public void Print()
    {
        Console.WriteLine($"{V} {Name} {Numbers.Count} {Parts.Count}");
        if (Next != null) { Next.Print(); }
        foreach (var part in Parts) { part.Print(); }
        foreach (int n in Numbers) { Console.Write(n + " "); }
        Console.WriteLine();
    }
}

struct Pair { public int A; public int B; }

struct Counter { public int N; public int Up() => ++N; }

sealed class Built
{
    public int V;
    public string Name;
    public Pair Pair;
    public Built? Inner;
    private readonly Counter _fixed;
    private readonly Counter _open;

    public Built(int v)
    {
        V = v;
        Name = "built";
        Action fill = () =>
        {
            V++;
            Name += V;
            Pair = new Pair { A = V, B = 2 };
            Inner = new Built { V = 100 + Pair.A, Name = "inner", Pair = new Pair { B = V } };
        };
        fill();
        fill();
        Action up = () => _fixed.Up(); // C# calls it on a copy, because a lambda cannot change a readonly field.
        up();
        _open.Up();
        Inner = new Built { V = V, Inner = Inner };
        Console.WriteLine($"{V} {Name} {Pair.A} {Pair.B} {_fixed.N} {_open.N}");
    }

    public Built() { Name = ""; }

    public void Print()
    {
        Console.WriteLine($"{V} {Name} {Pair.A} {Pair.B}");
        if (Inner != null) { Inner.Print(); }
    }
}

static class Program
{
    static void Main()
    {
        var item = new Item();
        item.Fill();
        item.Print();
        item.Whole();
        item.Print();
        new Built(3).Print();
    }
}

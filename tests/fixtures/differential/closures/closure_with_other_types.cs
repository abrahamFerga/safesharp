using System;
using System.Collections.Generic;

interface IShape { [System.Diagnostics.Contracts.Pure] int Area(); void Grow(int by); }

sealed class Square : IShape { private int _side; public Square(int side) { _side = side; } public int Area() => _side * _side; public void Grow(int by) { _side += by; } }

sealed class Line : IShape { public int Length = 1; public int Area() => 0; public void Grow(int by) => Length += by; }

sealed class Person : IComparable<Person>, IEquatable<Person>
{
    public int Age;
    public string Name = "";
    static bool Any(Func<bool> f) => f();
    public int CompareTo(Person? other) => other == null ? 1 : Age - other.Age;
    public bool Equals(Person? other) => other != null && Any(() => Age == other!.Age);
    public override int GetHashCode() => Age;
}

sealed class Door : IDisposable
{
    private readonly string _name;
    public int Uses;
    public Door(string name) { _name = name; }
    public void Dispose() => Console.WriteLine($"{_name} closed after {Uses}");
}

static class Program
{
    static void Do(Action a) => a();
    static int Sum(in List<IShape> shapes, Func<int, int> f) { int sum = 0; foreach (var s in shapes) { sum += f(s.Area()); } return sum; }
    static bool Test(Predicate<IShape> p, in IShape s) => p(s);

    static int Main(string[] args)
    {
        // Objects behind an interface.
        var shapes = new List<IShape> { new Square(3), new Line(), new Square(1) };
        shapes.Sort((a, b) => a.Area() - b.Area());
        Console.WriteLine(Sum(in shapes, area => area + args.Length));
        Console.WriteLine(shapes.FindIndex(s => s is Square q && q.Area() > 1) + shapes.RemoveAll(s => s is Line));
        IShape shape = new Square(2);
        Do(() => { shape.Grow(1); Console.WriteLine(shape.Area()); shape = new Line { Length = 4 }; });
        Console.WriteLine(Test(s => s is Line, in shape));
        var last = new Square(5);
        Console.WriteLine(Test(s => s.Area() == 25, last));

        // Own order and equality. A lambda lends its object on.
        var people = new List<Person> { new Person { Age = 9, Name = "a" }, new Person { Age = 4, Name = "b" } };
        people.Sort();
        people.Sort((a, b) => b.CompareTo(a));
        Console.WriteLine(people[0].Name + people.Exists(p => people.Contains(p)));
        Predicate<Person> same = p => p.Equals(people[1]);
        var other = new Person { Age = 4 };
        Console.WriteLine(same(other));
        Func<Person, bool> takes = p => people.Contains(p);
        Console.WriteLine(takes(other));

        // Objects that are disposed, also inside of a lambda.
        using var front = new Door("front");
        Do(() => { front.Uses++; using var back = new Door("back") { Uses = front.Uses + 6 }; front.Uses += back.Uses; });

        // Members of values, formats, arrays and tested failures in a lambda.
        string text = " 1, 22,3 ";
        int total = 0;
        Do(() => { foreach (string part in text.Split(',')) { if (int.TryParse(part.Trim(), out int n)) { total += n; } } });
        Console.WriteLine($"{total:D4} {text.Trim().ToUpperInvariant()}");
        int[] numbers = new int[] { 3, 1, 2 };
        Do(() => { Array.Sort(numbers); total = checked(total * 2); });
        Console.WriteLine($"{numbers[0]}{numbers[1]}{numbers[2]} {total}");
        Func<int, int> check = v => v > 0 ? v : throw new ArgumentException("negative");
        Console.WriteLine(check(1));
        return 0;
    }
}

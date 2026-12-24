using System;
using System.Collections.Generic;
using System.Diagnostics.Contracts;

interface IShape
{
    [Pure] double Area();
    void Scale(double factor);
}

interface IOrder<T>
{
    [Pure] bool IsBefore(in T a, in T b);
}

interface IWork<TShared>
{
    [Pure] void Run(int thread, in TShared shared);
}

interface IMaker<T> { T Make(int n); }

sealed class Circle : IShape
{
    private double _r;
    public Circle(double r) { _r = r; }
    public double Area() => _r * _r * 3;
    public void Scale(double factor) { _r *= factor; }
}

struct Square : IShape
{
    public double Side;
    public double Area() => Side * Side;
    public void Scale(double factor) { Side *= factor; }
}

sealed class Person { public string Name; public int Age; public Person(string name, int age) { Name = name; Age = age; } }

struct ByAge : IOrder<Person>
{
    public bool Down;
    public bool IsBefore(in Person a, in Person b) => Down ? a.Age > b.Age : a.Age < b.Age;
}

sealed class ByName : IOrder<Person>
{
    public bool IsBefore(in Person a, in Person b) => a.Name.Length < b.Name.Length;
}

sealed class PersonMaker : IMaker<Person>
{
    public Person Make(int n) => new Person($"p{n}", n);
}

static class Program
{
    static double Grow<T>(ref T shape, double factor) where T : IShape
    {
        double before = shape.Area();
        shape.Scale(factor);
        return shape.Area() - before;
    }

    static double Show<T>(in T shape) where T : IShape => shape.Area();

    static double Try<T>(in T shape) where T : unmanaged, IShape
    {
        shape.Scale(10);
        return shape.Area();
    }

    static void Sort<T, TOrder>(ref T?[] items, in TOrder order) where TOrder : IOrder<T>
    {
        for (int i = 1; i < items.Length; i++)
        {
            for (int j = i; j > 0 && items[j] != null && items[j - 1] != null; j--)
            {
                ref readonly T? a = ref items[j];
                ref readonly T? b = ref items[j - 1];
                if (a == null || b == null || !order.IsBefore(in a, in b)) { break; }
                T? x = Take(ref items[j]);
                items[j] = Take(ref items[j - 1]);
                items[j - 1] = x;
            }
        }
    }

    static T? Take<T>(ref T? place) { T? x = place; place = default; return x; }

    static void Fill<T, TMaker>(ref List<T> list, ref TMaker maker, int n) where TMaker : IMaker<T>
    {
        for (int i = 0; i < n; i++) { list.Add(maker.Make(i * 7 % 5)); }
    }

    static int Main()
    {
        var c = new Circle(2);
        Console.WriteLine((int)Grow(ref c, 2));
        var s = new Square { Side = 3 };
        Console.WriteLine((int)Grow(ref s, 2));
        Console.WriteLine((int)Try(in s));
        Console.WriteLine((int)Show(in s) + (int)Show(in c));
        var people = new Person?[4];
        for (int i = 0; i < 4; i++) { people[i] = new Person($"n{i * i * i}", i * 7 % 5); }
        var order = new ByAge { Down = true };
        Sort(ref people, in order);
        Print(in people);
        var byName = new ByName();
        Sort(ref people, in byName);
        Print(in people);
        var maker = new PersonMaker();
        var list = new List<Person>();
        Fill(ref list, ref maker, 4);
        foreach (var p in list) { Console.WriteLine(p.Name); }
        return 0;
    }

    static void Print(in Person?[] people)
    {
        for (int i = 0; i < people.Length; i++)
        {
            ref readonly Person? p = ref people[i];
            if (p != null) { Console.WriteLine($"{p.Name} {p.Age}"); }
        }
    }
}

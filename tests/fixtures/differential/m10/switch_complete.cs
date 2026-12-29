using System;

// Switch expressions that cover every value without '_', which C# would reject as unreachable.
sealed class Node
{
    public int Value;
    public Node? Next;
}

struct Flags
{
    public bool A;
    public bool B;
}

readonly struct Cat
{
    public Cat(int age)
    {
        Age = age;
    }

    public int Age { get; }
}

readonly struct Dog;

union Pet(Cat, Dog);

static class Program
{
    static int Of(Node? node) => node switch
    {
        null => -1,
        { Next: null, Value: var value } => value,
        { Next.Value: var next } => next * 10,
    };

    static int Of(Flags flags) => flags switch
    {
        { A: true, B: true } => 3,
        { A: true } => 2,
        { B: true } => 1,
        { A: false, B: false } => 0,
    };

    static int Of(Pet pet) => pet switch
    {
        Cat { Age: > 5 } => 1,
        Cat { Age: <= 5 } => 2,
        Dog => 3,
    };

    static int Of(string? text) => text switch
    {
        { Length: > 2 } => 1,
        { Length: var length } => length * 10,
        null => 7,
    };

    static void Main()
    {
        Console.WriteLine($"{Of((Node?)null)} {Of(new Node { Value = 4 })} {Of(new Node { Next = new Node { Value = 6 } })}");
        Console.WriteLine($"{Of(new Flags { A = true, B = true })} {Of(new Flags { A = true })} {Of(new Flags { B = true })} {Of(new Flags())}");
        Console.WriteLine($"{Of(new Cat(6))} {Of(new Cat(5))} {Of(new Dog())}");
        Console.WriteLine($"{Of("abc")} {Of("ab")} {Of("")} {Of((string?)null)}");
    }
}

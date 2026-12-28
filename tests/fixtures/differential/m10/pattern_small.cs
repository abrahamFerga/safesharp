using System;
using System.Collections.Generic;

// Patterns that match everything or only a type, on numbers, unions, objects and type parameters.
readonly struct Cat
{
    public Cat(int age)
    {
        Age = age;
    }

    public int Age { get; }
}

struct Dog
{
    public int Weight;
}

union Pet(Cat, Dog, int);

sealed class Item
{
    public int Value;
}

static class Program
{
    static int Number(int i) => i switch
    {
        1 => 2,
        var x when x > 100 => -x,
        var x => x + 1,
    };

    static int OfUnion(Pet pet) => pet switch
    {
        Cat { Age: > 5 } => 1,
        Cat c => c.Age * 10,
        Dog { Weight: var weight } => weight,
        var other => other is int n ? n : 0,
    };

    static bool Both(Pet pet) => pet is Cat first and Cat second && first.Age == second.Age;

    static int Object(Item? item)
    {
        switch (item)
        {
            default:
                return item == null ? 0 : item.Value;
        }
    }

    static int Cases(Item? item)
    {
        switch (item)
        {
            case null:
                return -1;
            case { Value: 0 }:
                return -2;
            case var some:
                return some.Value;
        }
    }

    static void Main()
    {
        Console.WriteLine($"{Number(1)} {Number(5)} {Number(500)}");
        Console.WriteLine($"{OfUnion(new Cat(6))} {OfUnion(new Cat(2))} {OfUnion(new Dog { Weight = 7 })} {OfUnion(9)}");
        Console.WriteLine(Both(new Cat(3)));
        Console.WriteLine(Both(4));
        Console.WriteLine(5 is int five && five > 4);
        int number = 8;
        if (number is int copy)
        {
            number = 9;
            Console.WriteLine(copy + number);
        }

        Console.WriteLine(Object(new Item { Value = 3 }) + Object(null));
        Console.WriteLine($"{Cases(null)} {Cases(new Item())} {Cases(new Item { Value = 4 })}");
        List<int>? list = [1];
        Console.WriteLine(list is { Count: 1 } ? "one" : "other");
        Console.WriteLine($@"verbatim \ {number} ""quoted""");
    }
}

using System;
using System.Collections.Generic;

sealed class Person
{
    public int Age;
    public int Id;
    public string Name;

    public Person(int age, int id, string name)
    {
        Age = age;
        Id = id;
        Name = name;
    }
}

struct Point
{
    public int X;
    public int Y;
}

static class Program
{
    static int Next(ref uint seed, int below)
    {
        seed = seed * 1103515245u + 12345u;
        return (int)((seed >> 16) % (uint)below);
    }

    static int KeyOf(ref uint seed, int kind, int i, int count) => kind switch
    {
        0 => Next(ref seed, 30000),
        1 => Next(ref seed, 5),
        2 => i,
        3 => count - i,
        4 => 0,
        _ => i < count / 2 ? i : count - i,
    };

    // The order of equal elements is visible, so all of them are in the checksum.
    static void SortAll(ref uint seed, int count, int kind)
    {
        var people = new List<Person>();
        var points = new List<Point>();
        var texts = new List<string>();
        for (int i = 0; i < count; i++)
        {
            int key = KeyOf(ref seed, kind, i, count);
            people.Add(new Person(key, i, $"p{key}"));
            var point = new Point();
            point.X = key;
            point.Y = i;
            points.Add(point);
            texts.Add($"{key % 10}:{i}");
        }

        int calls = 0;
        people.Sort((a, b) => { calls++; return a.Age - b.Age; });
        points.Sort((a, b) => b.X - a.X);
        texts.Sort((a, b) => (int)a[0] - (int)b[0]);
        uint sum = 17;
        foreach (var person in people)
        {
            sum = sum * 31u + (uint)person.Id;
        }

        points.ForEach(p => sum = sum * 31u + (uint)p.Y);
        texts.ForEach(t =>
        {
            for (int i = 0; i < t.Length; i++)
            {
                sum = sum * 31u + (uint)t[i];
            }
        });
        int limit = count / 2;
        int removed = people.RemoveAll(p => p.Id < limit || p.Age % 3 == 0);
        foreach (var person in people)
        {
            sum = sum * 31u + (uint)person.Id;
        }

        Console.WriteLine($"{count} {kind} {calls} {sum} {removed} {people.Count} {people.Capacity}");
        Console.WriteLine($"{people.FindIndex(p => p.Id == count - 1)} {people.FindLastIndex(p => p.Age > 2)} {people.Exists(p => p.Name == "p1")} {people.TrueForAll(p => p.Age >= 0)}");
        Console.WriteLine($"{texts.RemoveAll(t => t[0] == '1')} {texts.Count} {points.RemoveAll(p => p.Y % 2 == 1)} {points.Count}");
    }

    static void Main()
    {
        uint seed = 7;
        foreach (int count in new int[] { 0, 1, 2, 3, 4, 15, 16, 17, 18, 40, 100, 257, 1000 })
        {
            for (int kind = 0; kind < 6; kind++)
            {
                SortAll(ref seed, count, kind);
            }
        }

        // This comparison chooses its answers to be as slow as possible, so the sort becomes a heap sort.
        const int Many = 3000;
        var values = new int[Many];
        var list = new List<int>();
        for (int i = 0; i < Many; i++)
        {
            values[i] = Many;
            list.Add(i);
        }

        int solid = 0;
        int candidate = 0;
        int comparisons = 0;
        list.Sort((a, b) =>
        {
            comparisons++;
            if (values[a] == Many && values[b] == Many)
            {
                if (a == candidate)
                {
                    values[a] = solid++;
                }
                else
                {
                    values[b] = solid++;
                }
            }

            if (values[a] == Many)
            {
                candidate = a;
            }
            else if (values[b] == Many)
            {
                candidate = b;
            }

            return values[a] - values[b];
        });
        uint sum = 17;
        list.ForEach(x => sum = sum * 31u + (uint)x);
        Console.WriteLine($"{comparisons} {sum}");

        // These contradict themselves, but .NET does not notice. No object gets lost.
        var people = new List<Person>();
        for (int i = 0; i < 16; i++)
        {
            people.Add(new Person(i, i, "x"));
        }

        people.Sort((a, b) => -1);
        foreach (var person in people)
        {
            Console.Write($"{person.Id} ");
        }

        Console.WriteLine();
        var numbers = new List<int>();
        for (int i = 0; i < 50; i++)
        {
            numbers.Add(i);
        }

        numbers.Sort((a, b) => 1);
        numbers.ForEach(x => Console.Write($"{x} "));
        Console.WriteLine();
        var found = people.Find(p => p.Age == 3);
        if (found != null)
        {
            found.Name = "found";
        }

        Console.WriteLine(people.Exists(p => p.Name == "found"));
        Console.WriteLine(people.Find(p => p.Age > 99) == null);
        Console.WriteLine(numbers.Find(x => x < 7));
        Console.WriteLine(new List<int>().Find(x => true));
    }
}

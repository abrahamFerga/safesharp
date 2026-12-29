using System;
using System.Collections.Generic;

interface IShape { int Area(); }

sealed class P : IComparable<P>, IEquatable<P>, IShape
{
    public int K;
    public int Id;
    public P(int k, int id) { K = k; Id = id; }
    public int CompareTo(P? o) { Console.Write("."); return o == null ? 1 : K.CompareTo(o.K); }
    public bool Equals(P? o) => o != null && K == o.K;
    public override int GetHashCode() => K.GetHashCode();
    public int Area() => K;
}

struct S : IComparable<S>, IEquatable<S>
{
    public int K;
    public int Id;
    public int CompareTo(S o) => K.CompareTo(o.K);
    public bool Equals(S o) => K == o.K;
}

enum E { A = 3, B = 1 }

static class Program
{
    static int Order<T>(T a, T b) where T : IComparable<T>, IEquatable<T> => a.Equals(b) ? 100 : a.CompareTo(b);

    static void Main()
    {
        var objects = new P?[40];
        for (int i = 0; i < objects.Length; i++)
        {
            objects[i] = i % 7 == 6 ? null : new P(i * 7 % 5, i);
        }

        Array.Sort(objects);
        Console.WriteLine();
        foreach (var p in objects)
        {
            Console.Write(p == null ? "- " : $"{p.K}/{p.Id} ");
        }

        Console.WriteLine();
        var structs = new S[60];
        for (int i = 0; i < structs.Length; i++)
        {
            structs[i] = new S { K = i * 13 % 11, Id = i };
        }

        Array.Sort(structs);
        foreach (var s in structs)
        {
            Console.Write($"{s.K}/{s.Id} ");
        }

        Console.WriteLine(Array.IndexOf(structs, new S { K = 4 }));
        Console.WriteLine(Array.LastIndexOf(structs, new S { K = 4 }));
        var numbers = new[] { 3.5, double.NaN, -0.0, 0.0, -7, double.NaN };
        Array.Sort(numbers);
        foreach (double d in numbers)
        {
            Console.Write($"{d} ");
        }

        Console.WriteLine();
        var words = new[] { "pear", "Apple", "fig", "apple", "Fig", "" };
        Array.Sort(words);
        Console.WriteLine(string.Join(",", words));
        string?[] maybe = { "b", null, "a", null };
        Array.Sort(maybe);
        Console.WriteLine(string.Join(",", maybe));
        var enums = new[] { E.A, E.B };
        Array.Sort(enums);
        Console.WriteLine((int)enums[0]);
        var list = new List<string> { "b", "a" };
        list.Sort();
        string[] sorted = list.ToArray();
        Console.WriteLine($"{sorted[0]} {list.BinarySearch("b")}");
        Console.WriteLine($"{Order(1, 2)} {Order("b", "a")} {Order('a', 'a')} {Order(double.NaN, 1.0)} {Order(true, false)}");
        Console.WriteLine($"{5.GetHashCode()} {'a'.GetHashCode()} {(-5L).GetHashCode()} {true.GetHashCode()} {7u.CompareTo(8u)} {"a".GetHashCode() == "a".GetHashCode()} {"b".CompareTo("a")} {string.Compare("a", null)}");
        IShape shape = new P(9, 0);
        Console.WriteLine(shape is P ? shape.Area() : 0);
        Array.Sort(new int[0]);
    }
}

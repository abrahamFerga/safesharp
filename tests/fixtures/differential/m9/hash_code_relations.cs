using System;
using System.Collections.Generic;

record struct P(int X, string? S);
record struct O(int A, int? B);
enum E1 { A, B = 3 }
enum E2 : sbyte { A, B = -1 }
struct Ow : IEquatable<Ow> { public int A; public Ow(int a) { A = a; } public bool Equals(Ow o) => A == o.A; public override int GetHashCode() => A * 2; public override bool Equals(object? o) => false; }

static class Program
{
    static void Main()
    {
        P p = new P(4, "x");
        Console.WriteLine(HashCode.Combine(p) == HashCode.Combine(p));
        Console.WriteLine(HashCode.Combine(new O(3, null)) == HashCode.Combine(unchecked(3 * -1521134295)));
        Console.WriteLine(HashCode.Combine(new O(3, 5)) == HashCode.Combine(unchecked(3 * -1521134295 + 5)));
        Console.WriteLine(HashCode.Combine((1, 2L)) == HashCode.Combine(HashCode.Combine(1, 2)));
        Console.WriteLine(HashCode.Combine((1, (2, (string?)"a"))) == HashCode.Combine(HashCode.Combine(1, HashCode.Combine(2, "a".GetHashCode()))));
        int? n = null;
        Console.WriteLine(HashCode.Combine(n, 1) == HashCode.Combine(0, 1));
        n = -1;
        Console.WriteLine(HashCode.Combine(n) == HashCode.Combine(-1L));
        Console.WriteLine(HashCode.Combine(n) == HashCode.Combine(-1));
        Console.WriteLine(HashCode.Combine(E1.B) == HashCode.Combine(3));
        Console.WriteLine(HashCode.Combine(E2.B) == HashCode.Combine((sbyte)-1));
        Console.WriteLine(HashCode.Combine(new Ow(6)) == HashCode.Combine(12));
        Console.WriteLine(HashCode.Combine((string?)null) == HashCode.Combine(0));
        Console.WriteLine(HashCode.Combine(HashCode.Combine(0)) == HashCode.Combine(0));
        Console.WriteLine(HashCode.Combine(true) == HashCode.Combine(1));
        Console.WriteLine(HashCode.Combine(ulong.MaxValue) == HashCode.Combine(0));
        (int?, string?) t = (null, null);
        Console.WriteLine(HashCode.Combine(t) == HashCode.Combine(HashCode.Combine(0, 0)));
        Console.WriteLine(HashCode.Combine(1,2,3,4,5,6,7) == HashCode.Combine(1,2,3,4,5,6,7));
        Console.WriteLine(HashCode.Combine(1,"a",3,4,5,6,7,8L) == HashCode.Combine(1,"a",3,4,5,6,7,8));
        var h = new HashCode();
        for (int i = 1; i < 9; i++) { h.Add((long)i); } Console.WriteLine(h.ToHashCode() == HashCode.Combine(1, 2, 3, 4, 5, 6, 7, 8));
    }
}

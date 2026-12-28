using System;
using System.Collections.Generic;
record struct P(int X, int Y);
readonly struct Own : IEquatable<Own>, IComparable<Own>
{
    public readonly int A; public readonly int B; public Own(int a, int b) { A = a; B = b; }
    public bool Equals(Own other) => A == other.A;
    public override int GetHashCode() => A;
    public int CompareTo(Own other) => B.CompareTo(other.B);
}
sealed class Id : IEquatable<Id>
{
    public int V; public Id(int v) { V = v; }
    public bool Equals(Id? o) => o != null && V == o.V;
    public override int GetHashCode() => V;
}
static class Program
{
    static bool Same<T>(T a, T b) where T : IEquatable<T> => a.Equals(b);
    static void Main()
    {
        var m = new Dictionary<(int, string), int> { [(1, "a")] = 5 };
        Console.WriteLine(m[(1, "a")]); Console.WriteLine(m.ContainsKey((1, "b")));
        var ps = new Dictionary<P, int> { [new P(1, 2)] = 7 };
        Console.WriteLine(ps[new P(1, 2)]); Console.WriteLine(new P(1, 2) == new P(1, 2));
        var l = new List<P> { new P(1, 2), new P(3, 4) };
        Console.WriteLine(l.IndexOf(new P(3, 4)));
        var o = new List<Own> { new Own(1, 9), new Own(2, 3), new Own(3, 5) };
        o.Sort(); foreach (var x in o) { Console.Write(x.A); }
        Console.WriteLine(); Console.WriteLine(o.IndexOf(new Own(1, 77)));
        var os = new HashSet<Own> { new Own(1, 1) }; Console.WriteLine(os.Add(new Own(1, 2)));
        Console.WriteLine(new Own(1, 1).Equals(new Own(1, 2)));
        Console.WriteLine(Same(new Own(4, 1), new Own(4, 2)));
        Console.WriteLine(Same((1, 2.5), (1, 2.5)));
        Console.WriteLine(Same((1, 2), (1, 3)));
        Console.WriteLine(Same(new P(1, 2), new P(1, 2)));
        var n = new List<int?> { 1, null, 3 }; Console.WriteLine(n.IndexOf(null)); Console.WriteLine(n.Contains(3));
        var q = new PriorityQueue<(int, string?), int>(); q.Enqueue((1, "x"), 5); q.Enqueue((2, "y"), 1);
        var (a, b) = q.Dequeue(); Console.WriteLine(a); Console.WriteLine(b);
        if (q.TryDequeue(out var e, out int pr)) { Console.WriteLine(e.Item2); Console.WriteLine(pr); }
        var sd = new SortedDictionary<Own, (int, string?)>(); sd[new Own(1, 5)] = (5, "five"); sd[new Own(2, 1)] = (1, "one");
        foreach (var (k, v) in sd) { Console.Write(k.B); Console.WriteLine(v.Item2); }
        var ids = new Dictionary<Id, (int, int)>(); ids[new Id(3)] = (1, 2); Console.WriteLine(ids[new Id(3)].Item2);
        var fl = new List<(double, int)> { (double.NaN, 1), (0.0, 2) }; Console.WriteLine(fl.IndexOf((double.NaN, 1))); Console.WriteLine(fl.IndexOf((-0.0, 2)));
        int?[] arr = { 4, null }; Console.WriteLine(Array.IndexOf(arr, null));
        var set = new HashSet<(P, int)> { (new P(1, 1), 2) }; Console.WriteLine(set.Contains((new P(1, 1), 2)));
        var pq2 = new PriorityQueue<int, Own>(); pq2.Enqueue(1, new Own(1, 3)); pq2.Enqueue(2, new Own(1, 2)); Console.WriteLine(pq2.Dequeue());
    }
}

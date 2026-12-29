using System;
using System.Collections.Generic;
sealed class Node { public int V; public Node(int v) { V = v; } }
sealed class Heap { private readonly List<Node> _l = new(); private Node?[] _a = new Node?[4]; public void Add(int v) { _l.Add(new Node(v)); int i = _l.Count - 1; while (i > 0 && _l[i].V < _l[(i - 1) / 2].V) { int p = (i - 1) / 2; (_l[i], _l[p]) = (_l[p], _l[i]); i = p; } } public void Show() { foreach (var n in _l) { Console.Write(n.V + " "); } Console.WriteLine(); } public void Arr() { _a[1] = new Node(5); (_a[0], _a[1]) = (_a[1], _a[0]); Console.WriteLine($"{_a[0]!.V} {_a[1] == null}"); } }
static class Program
{
    static void Sort(List<Node> l) { for (int i = 0; i < l.Count; i++) { for (int j = i + 1; j < l.Count; j++) { if (l[j].V < l[i].V) { (l[i], l[j]) = (l[j], l[i]); } } } }
    static void Sort2(ref List<int[]> l) { (l[0], l[l.Count - 1]) = (l[l.Count - 1], l[0]); }
    static void Main()
    {
        var h = new Heap(); foreach (int i in new[] { 5, 3, 8, 1, 9, 2 }) { h.Add(i); } h.Show(); h.Arr();
        var a = new Node?[] { new Node(1), new Node(2), null };
        int x = 1; (a[x], a[x]) = (a[x], a[x]); (a[0], a[x + 1]) = (a[x + 1], a[0]);
        Console.WriteLine($"{a[0] == null} {a[1]!.V} {a[2]!.V}");
        var l = new List<string[]> { new[] { "a" }, new[] { "b", "c" } }; (l[0], l[1]) = (l[1], l[0]); (l[0], l[0]) = (l[0], l[0]); Console.WriteLine(l[0].Length + l[1][0]);
        int[]?[] g = { new[] { 1 }, new[] { 2, 3 } }; (g[0], g[1]) = (g[1], g[0]); Console.WriteLine(g[0]!.Length); var big = new List<int[]> { new[] { 1 }, new[] { 2 }, new[] { 3 } }; Sort2(ref big); Console.WriteLine(big[0][0]); Sort(new List<Node> { new Node(4), new Node(2) }); var fresh = new List<Node> { new Node(1), new Node(2) }; (fresh[0], fresh[1]) = (new Node(3), new Node(4)); Console.WriteLine(fresh[0].V + fresh[1].V);
    }
}

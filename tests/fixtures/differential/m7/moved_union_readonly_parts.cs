using System;

public sealed class Node { public int V; public Node(int v) { V = v; } }
public struct Counter { public int N; public Counter(int n) { N = n; } public int Up() { N++; return N; } }
public struct Inner { public readonly Counter C; public Counter D; public Inner(int n) { C = new Counter(n); D = new Counter(n); } public int Both() => C.Up() + D.Up(); }
public struct Good
{
    public Node? O;
    public readonly Counter J;
    public readonly Inner I;
    public Good(Node o) { O = o; J = new Counter(3); J.Up(); I = new Inner(10); }
    public int OnField() { J.Up(); J.Up(); return J.N; }
}
public union U(Good, int);

public static class Program
{
    static void Main()
    {
        U u = new Good(new Node(4));
        if (u is Good g) { Console.WriteLine($"{g.OnField()} {g.J.Up()} {g.J.Up()} {g.J.N} {g.I.Both()} {g.I.C.Up()} {g.I.D.Up()} {g.I.C.N} {g.I.D.N}"); }
        if (u is Good h) { Console.WriteLine($"{h.OnField()} {h.J.N} {h.I.C.N} {h.I.D.N} {h.O!.V}"); }
    }
}

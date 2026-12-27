using System;

public sealed class Node { public int V; public Node(int v) { V = v; } }
public struct Small { public int K; public Small(int k) { K = k; } }
public union U(Node, Small);
public sealed class Holder
{
    public U A;
    public Holder(U a) { A = a; }
    public Holder Self() => this;
    public ref U Ref() => ref A;
}

public static class M
{
    public static bool Make(out U u) { u = new Node(6); return true; }
}

public sealed class Lending
{
    public int L = new Holder(new Node(4)).Self().A is Node n ? n.V : 0;
    public int R = new Holder(new Node(5)).Ref() is Node n ? n.V : 0;
    public int S = new Holder(new Small(7)).Self().A switch { Node n => n.V, Small s => s.K + 100 };
    public int Twice = M.Make(out U u) && u is Node m && u is Node ? m.V : 0;
    public int Nested = M.Make(out U v) && (v is Node m ? true : false) && m.V > 1 ? m.V + 10 : 0;
    public int P { get; } = new Holder(new Node(8)).Self().A is Node n ? n.V : 0;
    public Node Taken = M.Make(out U w) && w is Node m ? m : new Node(1);
}

public static class Program
{
    static Node Owned(U u) { return u is Node n ? n : new Node(0); }

    static void Main()
    {
        var l = new Lending();
        Console.WriteLine($"{l.L} {l.R} {l.S} {l.Twice} {l.Nested} {l.P} {l.Taken.V}");
        Console.WriteLine(Owned(new Node(9)).V + Owned(new Small(1)).V);
    }
}

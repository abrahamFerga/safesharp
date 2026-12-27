using System;
using SafeSharp;

public sealed class Node { public int V; }
public struct Counter { public int N; public int Next() { N++; return N; } }
public struct Part
{
    public Node? O;
    public Counter C;
    public Counter Own { get; }
    public Counter Free { get; set; }
    public Part(Node o) { O = o; C = new Counter(); C.Next(); Own = C; Free = C; }
    public int OnProperty() { return Own.Next() + Own.Next(); }
}
public union U(Part, int);

public static class Program
{
    static void Main()
    {
        Result<Part, int> r = new Ok<Part>(new Part(new Node()));
        if (r is Ok<Part> z)
        {
            Console.WriteLine($"{z.Value.C.Next()} {z.Value.C.Next()} {z.Value.Own.Next()} {z.Value.C.N}");
            z.Value.O!.V = 5;
        }

        if (r is Ok<Part> y) { Console.WriteLine($"{y.Value.C.N} {y.Value.Own.N} {y.Value.O!.V} {r.IsOk}"); }
        U u = new Part(new Node());
        if (u is Part p) { Console.WriteLine($"{p.Own.Next()} {p.Own.Next()} {p.OnProperty()} {p.Own.N}"); }
        if (u is Part q) { Console.WriteLine($"{q.Own.N} {q.C.N} {q.Free.N}"); }
    }
}

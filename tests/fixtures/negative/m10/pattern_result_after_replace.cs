sealed class N { public int V = 1; public N? Next; }
static class Program {
    static N? F(in N n) { if (n is { V: 1 } m) { return m; } return null; }
    static void Eat(N n) { System.Console.WriteLine(n.V); }
    static void Main()
    {
        var n = new N { Next = new N() };
        var other = F(in n);
        n = new N(); if (other != null) { System.Console.WriteLine(other.V); }
    }
}

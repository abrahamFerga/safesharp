using System;
using System.Collections.Generic;

sealed class Node { public int V; public Node(int v) { V = v; } }
sealed class Good { public Node N; public Good(int i) { N = new Node(i); } }
sealed class Bad { }
struct Small { public Node? N; public int K; public Small(int k) { N = new Node(k); K = k; } public void Set() { (K, _) = (50, 1); } }
union U(Good, Bad);
union V(Small, Bad);

static class Program
{
    static void Main()
    {
        {
            U u = new Good(3); if (u is Good g) { (g, int k) = (new Good(9), 1); Console.WriteLine(g.N.V + k); }
        }

        {
            V v = new Small(3); if (v is Small s) { (s.K, _) = (8, 1); Console.WriteLine(s.K); }
        }

        {
            V v = new Small(3); if (v is Small s) { s.Set(); Console.WriteLine(s.K); } }
    }
}

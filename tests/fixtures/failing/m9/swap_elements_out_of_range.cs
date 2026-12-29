using System;
using System.Collections.Generic;
sealed class Node { public int V; }
static class Program
{
    static void Main()
    {
        var l = new List<Node> { new Node() }; Console.WriteLine("b"); (l[0], l[1]) = (l[1], l[0]); }
}

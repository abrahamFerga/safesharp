using System;
using System.Collections.Generic;
sealed class N { public int V; public List<int> L = new() { 1, 2 }; public int Pop() { L.Clear(); return 1; } }
static class Program { static void Main() { var a = new N(); (a.V, a.L[0]) = (a.Pop(), 5); Console.WriteLine(a.V); } }

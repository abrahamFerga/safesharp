using System.Collections.Generic;
static class X { public static void AddAll(this List<int> a, in List<int> b) { foreach (int i in b) { a.Add(i); } } }
static class Program { static void Main() { List<int> a = [1]; a.AddAll(in a); } }

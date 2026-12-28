sealed class N { public int V; }
static class Program { static void Main() { var n = new N(); N?[] a = [n, n]; System.Console.WriteLine(a.Length); } }

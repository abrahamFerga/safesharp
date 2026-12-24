sealed class Node
{
    public string Name { get; set; }
    public Node(string name) { Name = name; }
    public Node? Next;
}

static class Program
{
    static string Same(string s) => s;

    static void Fill(string value, ref string first, out string second) { first = value; second = value; }

    static string Longest(string a, string b) => a.Length >= b.Length ? a : b;

    static int Main()
    {
        int n = 3;
        string a = "text" + n;
        string b = a, c = b;
        a = "other";
        System.Console.WriteLine(a + b + c);
        var node = new Node(b);
        b = "b" + n;
        node.Next = new Node(node.Name) { Name = node.Name + "'" };
        System.Console.WriteLine(node.Name + node.Next.Name + c);
        string kept = node.Next.Name;
        node.Next = null;
        System.Console.WriteLine(kept);
        node.Name = node.Name;
        node = new Node(kept) { Next = new Node(Same(kept)) };
        kept = "gone";
        System.Console.WriteLine(node.Name + node.Next!.Name + kept);
        Fill("filled" + n, ref a, out string filled);
        System.Console.WriteLine(a + filled + (a == filled));
        Fill(a + "!", ref a, out filled);
        System.Console.WriteLine(a);
        System.Console.WriteLine(Longest(a, "z" + n) + Longest("z", a) + (n > 2 ? a : filled));
        return Same(Same(a)).Length;
    }
}

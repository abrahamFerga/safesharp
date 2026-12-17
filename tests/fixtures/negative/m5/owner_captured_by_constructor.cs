sealed class Leaf { public int Value; }
sealed class Node { public Leaf Leaf; public Node(Leaf leaf) { Leaf = leaf; } }

static class Program
{
    static int Main()
    {
        var leaf = new Leaf();
        var node = new Node(leaf);
        return node.Leaf.Value + leaf.Value;
    }
}

sealed class Leaf { public int Value; public Leaf(int value) { Value = value; } }
sealed class Node { public Leaf Leaf; public Node(Leaf leaf) { Leaf = leaf; } }

static class Program
{
    static void Replace(ref Leaf leaf, int value) { leaf = new Leaf(leaf.Value + value); }
    static void ReplaceInside(ref Node node) { node.Leaf = new Leaf(node.Leaf.Value * 2); Replace(ref node.Leaf, 1); }

    static int Main()
    {
        var node = new Node(new Leaf(3));
        Replace(ref node.Leaf, 4);
        ReplaceInside(ref node);
        ReplaceInside(ref node);
        return node.Leaf.Value;
    }
}

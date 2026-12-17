sealed class Leaf { public int Value; }
sealed class Node { public Leaf Leaf = new Leaf(); }

static class Program
{
    static int Main()
    {
        var node = new Node();
        ref readonly int r = ref node.Leaf.Value;
        node.Leaf = new Leaf();
        return r;
    }
}

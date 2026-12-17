sealed class Leaf { public int Value; }
sealed class Node { public Leaf Leaf = new Leaf(); }

static class Program
{
    static int Take(Leaf leaf) => leaf.Value;

    static int Main()
    {
        var node = new Node();
        ref Node r = ref node;
        return Take(r.Leaf);
    }
}

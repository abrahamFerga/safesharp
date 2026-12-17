sealed class Leaf { public int Value; }
sealed class Node
{
    public Leaf Leaf;
    public int Copy;
    public Node(Leaf leaf)
    {
        Copy = Leaf.Value;
        Leaf = leaf;
    }
}
static class Program { static int Main() { return new Node(new Leaf()).Copy; } }

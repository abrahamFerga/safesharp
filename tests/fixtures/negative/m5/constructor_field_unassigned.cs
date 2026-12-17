sealed class Leaf { }
sealed class Node
{
    public Leaf Leaf;
    public Node(bool assign)
    {
        Leaf = Make(assign);
        if (assign) Other = new Leaf();
    }
    public Leaf Other;
    static Leaf Make(bool b) => new Leaf();
}
static class Program { static int Main() { var n = new Node(true); return 0; } }

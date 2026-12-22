sealed class Node
{
    public int Value;
    public Node? Next;
    public Node(int value, Node? next) { Value = value; Next = next; }
}

static class Program
{
    static Node? Take(ref Node? slot) { var taken = slot; slot = null; return taken; }

    static int Main()
    {
        var heads = new Node?[3];
        for (int i = 0; i < heads.Length; i++)
        {
            for (int k = 0; k <= i; k++)
            {
                heads[i] = new Node(k, Take(ref heads[i]));
            }
        }

        int total = 0;
        for (int i = 0; i < heads.Length; i++)
        {
            var n = heads[i];
            while (n != null)
            {
                total += n.Value + 1;
                n = n.Next;
            }
        }

        return total;
    }
}

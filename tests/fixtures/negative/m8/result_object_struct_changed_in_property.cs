using SafeSharp;

sealed class Node
{
    public int Value;
    public Node? Next;
    public Node(int value) { Value = value; }
}

struct Pair
{
    public Node? Left;
    public int Count;
    public Pair(int value) { Left = new Node(value); Count = value; }
    public void Bump() { Count++; }
}

static class Program
{
    static int Main()
    {
        Result<Pair, int> result = new Ok<Pair>(new Pair(1));
        if (result is Ok<Pair> ok)
        {
            ok.Value.Bump();
            return ok.Value.Count;
        }

        return 0;
    }
}

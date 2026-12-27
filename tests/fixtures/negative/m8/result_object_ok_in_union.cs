using SafeSharp;

sealed class Node
{
    public int Value;
    public Node? Next;
    public Node(int value) { Value = value; }
}

struct Late { public int At; public Late(int at) { At = at; } }

union Content(Ok<Node>, Late);

static class Program
{
    static int Main()
    {
        Content content = new Late(3);
        return content is Late ? 1 : 0;
    }
}

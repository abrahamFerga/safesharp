// A reference into an array keeps the owner of the array in place until the end of its scope, while the reference
// through which it was found moves on to another object.
sealed class Node
{
    public int Value;
    public int[] Items = new int[2];
    public Node? Next;

    public Node(int value)
    {
        Value = value;
    }
}

static class Program
{
    static int Attach(ref Node node)
    {
        node.Next = new Node(node.Value + 1);
        return 1;
    }

    static int Walk(ref Node? cursor, ref Node other)
    {
        ref int item = ref cursor!.Items[Attach(ref other)];
        item = 7;
        cursor = ref cursor!.Next;
        item += cursor!.Value;
        return item;
    }

    static void Main()
    {
        Node? first = new Node(1);
        first.Next = new Node(2);
        Node other = new Node(5);
        System.Console.WriteLine(Walk(ref first, ref other));

        int sum;
        {
            ref Node? cursor = ref first;
            ref int item = ref cursor!.Items[Attach(ref other)];
            item *= 10;
            cursor = ref cursor!.Next;
            item += cursor!.Value;
            sum = item;
        }

        System.Console.WriteLine(sum);
        System.Console.WriteLine(first!.Items[0] * 1000 + first!.Items[1]);
        System.Console.WriteLine(other.Next!.Value);
    }
}

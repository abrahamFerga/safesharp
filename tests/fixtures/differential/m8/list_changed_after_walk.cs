sealed class Node { public int Value; public Node? Next; }

static class Program
{
    static int Main()
    {
        var head = new Node();
        head.Next = new Node();
        head.Next.Value = 2;
        ref Node? cursor = ref head.Next;
        while (cursor != null)
        {
            cursor.Value = cursor.Value * 10;
            cursor = ref cursor.Next;
        }

        head.Next!.Value = head.Next!.Value + 1;
        return head.Next!.Value;
    }
}

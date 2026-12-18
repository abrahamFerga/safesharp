// The loop keeps the array that it started with, while the reference to the object around it moves on.
sealed class Node
{
    public Node? Next;
    public int[] Items;
    public int[]? More;

    public Node(int[] items, Node? next)
    {
        Items = items;
        Next = next;
    }
}

static class Program
{
    static int ByParameter(ref Node node)
    {
        int sum = 0;
        foreach (int item in node.Items)
        {
            sum = sum * 10 + item;
            if (node.Next != null)
            {
                node = ref node.Next;
            }
        }

        return sum * 10 + node.Items.Length;
    }

    static int ByReadOnlyParameter(in Node node)
    {
        int sum = 0;
        foreach (int item in node.Items)
        {
            sum = sum * 10 + item;
            if (node.Next != null)
            {
                node = ref node.Next;
            }
        }

        return sum * 10 + node.Items.Length;
    }

    static int Nullable(ref Node? node)
    {
        int sum = 0;
        foreach (int item in node!.More!)
        {
            sum = sum * 10 + item;
            if (node != null)
            {
                node = ref node.Next;
            }
        }

        return node == null ? sum : -sum;
    }

    static int Nested(ref Node node)
    {
        int sum = 0;
        foreach (int outer in node.Items)
        {
            foreach (int inner in node.Items)
            {
                sum = sum * 3 + outer * inner;
                if (node.Next != null)
                {
                    node = ref node.Next;
                }
            }
        }

        return sum;
    }

    static Node Create()
    {
        var last = new Node(new int[] { 4 }, null);
        var middle = new Node(new int[] { 7, 8, 9, 5 }, last);
        return new Node(new int[] { 1, 2, 3 }, middle) { More = new int[] { 6, 5, 4, 3 } };
    }

    static void Main()
    {
        var node = Create();
        System.Console.WriteLine(ByParameter(ref node));
        System.Console.WriteLine(ByReadOnlyParameter(in node));
        System.Console.WriteLine(Nested(ref node));
        {
            ref readonly Node walk = ref node;
            int sum = 0;
            foreach (int item in walk.Items)
            {
                sum = sum * 10 + item;
                if (walk.Next != null)
                {
                    walk = ref walk.Next;
                }
            }

            System.Console.WriteLine(sum);
        }

        Node? start = node;
        System.Console.WriteLine(Nullable(ref start));
    }
}

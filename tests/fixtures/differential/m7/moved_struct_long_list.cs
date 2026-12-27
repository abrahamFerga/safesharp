using System;

// MovedStructTests runs this program with much longer lists, too. A class that contains itself only through a struct. Neither building nor freeing the list may need a deep stack.
struct Link
{
    public Node? Node;
    public int Weight;
}

sealed class Node
{
    public int Value;
    public Link Next;
    public Node(int value, Link next) { Value = value; Next = next; }
}

struct Wrapped { public Link Link; public string? Name; }

sealed class Far
{
    public Wrapped Left;
    public Wrapped Right;
    public Other? Other;
}

sealed class Other { public Far? Back; }

static class Program
{
    static Link Build(int count)
    {
        Link list = default;
        for (int i = 0; i < count; i++)
        {
            int weight = list.Weight + i % 3;
            list = new Link { Node = new Node(i, list), Weight = weight };
        }

        return list;
    }

    // Each step frees one node.
    static long Consume(Link list)
    {
        long sum = 0;
        while (list.Node != null)
        {
            sum += list.Node.Value + list.Weight;
            var next = list.Node.Next;
            list = next;
        }

        return sum;
    }

    static int Main()
    {
        const int Count = 500;
        var list = Build(Count);
        Console.WriteLine($"{list.Weight} {list.Node!.Value}");
        Console.WriteLine(Consume(list));

        // Freed as a whole: as a variable, by an assignment, in a field, and as a result that nobody takes.
        list = Build(Count);
        list = default;
        Console.WriteLine(list.Node == null);
        Build(Count);
        var far = new Far { Other = new Other() };
        far.Left.Link = Build(Count);
        far.Right = new Wrapped { Link = Build(Count), Name = "right" };
        far.Other!.Back = new Far { Left = new Wrapped { Link = Build(Count) } };
        far.Left.Link.Node = null;
        Console.WriteLine($"{far.Left.Link.Weight} {far.Right.Link.Weight} {far.Right.Name}");
        var last = Build(Count);
        Console.WriteLine(last.Weight);
        return 0;
    }
}

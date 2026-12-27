using System;

sealed class Node
{
    public int Value;
    public Link Next;
    public Node(int value) { Value = value; }
}

struct Link
{
    public Node? Node;
    public int Mark;

    public readonly string Show()
    {
        string text = "";
        ref readonly Node? at = ref Node;
        while (at != null)
        {
            text += at.Value + "/" + at.Next.Mark + " ";
            at = ref at.Next.Node;
        }

        return text;
    }
}

static class Program
{
    static void Append(ref Link list, int value)
    {
        ref Node? at = ref list.Node;
        while (at != null) { at = ref at.Next.Node; }
        at = new Node(value);
        at.Next.Mark = value + 1;
    }

    static int Sum(in Link list)
    {
        int sum = 0;
        ref readonly Link at = ref list;
        while (at.Node != null)
        {
            sum += at.Node.Value * 10 + at.Mark;
            at = ref at.Node.Next;
        }

        return sum + at.Mark;
    }

    static void Double(ref Link list)
    {
        ref Link at = ref list;
        while (at.Node != null)
        {
            at.Node.Value *= 2;
            at.Mark++;
            at = ref at.Node.Next;
        }
    }

    static int Main()
    {
        var list = new Link { Mark = 5 };
        for (int i = 0; i < 6; i++) { Append(ref list, i); }
        Console.WriteLine($"{list.Show()}{Sum(in list)}");
        Double(ref list);
        Console.WriteLine($"{list.Show()}{Sum(in list)}");
        var moved = list;
        list = default;
        Append(ref list, 9);
        Console.WriteLine($"{list.Show()}{moved.Show()}{Sum(in list)}");
        return 0;
    }
}

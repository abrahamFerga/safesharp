using System;
using System.Collections.Generic;

// ?. and ??=: what is evaluated, and what happens to temporary objects.
sealed class Node
{
    public int Value;
    public string? Name;
    public Node? Next;

    public Node(int value, string? name)
    {
        Value = value;
        Name = name;
    }

    public void Bump() => Value++;

    public int Get() => Value;

    public Node Copy() => new Node(Value * 2, Name);

    public Node? After() => Next;
}

struct Slot
{
    public Node? Node;
    public string? Text;
}

static class Program
{
    static Node? Make(int value)
    {
        Console.Write($"make{value} ");
        return value < 0 ? null : new Node(value, value == 0 ? null : "n" + value);
    }

    static int Say(int value)
    {
        Console.Write($"say{value} ");
        return value;
    }

    static string Text(string text)
    {
        Console.Write("text ");
        return text;
    }

    static void Main()
    {
        Node? none = null;
        Node? node = new Node(1, "one");
        none?.Bump();
        node?.Bump();
        Console.WriteLine(node?.Value ?? -1);
        Console.WriteLine(none?.Value ?? -1);
        Console.WriteLine(none?.Get() ?? Say(5));
        Console.WriteLine(node?.Get() ?? Say(6));
        Console.WriteLine(node?.Name ?? "nothing");
        Console.WriteLine(none?.Name ?? "nothing");
        string? name = node?.Name;
        Console.WriteLine(name);
        Console.WriteLine(node?.Name?.Length ?? 0);
        Console.WriteLine(none?.Name?.Length ?? 0);
        Console.WriteLine(Make(3)?.Name?.Substring(1) ?? "null");
        Console.WriteLine(Make(0)?.Name?.Substring(1) ?? "null");
        Console.WriteLine(Make(-1)?.Name?.Substring(1) ?? "null");
        Make(4)?.Bump();
        Make(-1)?.Bump();
        Console.WriteLine();
        Node? copy = Make(5)?.Copy();
        Console.WriteLine(copy!.Value);
        Node? missing = Make(-1)?.Copy();
        Console.WriteLine(missing == null);
        node!.Next = new Node(7, null);
        Console.WriteLine(node.Next?.Value ?? 0);
        Console.WriteLine(node?.Next?.Next?.Value ?? -2);
        Console.WriteLine(node?.Next?.Copy().Value ?? -3);
        Console.WriteLine(node?.After()?.Value ?? -4);
        if ((node?.Value ?? 0) > 1 && none?.Name == null)
        {
            Console.WriteLine("yes");
        }

        none ??= Make(8);
        none ??= Make(9);
        Console.WriteLine(none!.Value);
        none.Next ??= new Node(10, "ten");
        none.Next ??= Make(11);
        Console.WriteLine(none.Next!.Value);
        none.Next.Name ??= Text("a");
        node!.Next!.Name ??= Text("b");
        Console.WriteLine(none.Next.Name + node.Next.Name);
        string? word = null;
        word ??= Text("w") + "!";
        word ??= Text("never");
        Console.WriteLine(word);
        var slot = new Slot();
        slot.Node ??= new Node(12, null);
        slot.Text ??= slot.Node.Name;
        slot.Text ??= "slot";
        Console.WriteLine(slot.Node.Value + slot.Text);
        var nodes = new Node?[2];
        nodes[Say(1)] ??= new Node(13, null);
        nodes[Say(1)] ??= Make(14);
        Console.WriteLine(nodes[1]!.Value);
        Console.WriteLine(nodes[0]?.Value ?? 0);
        int[]? numbers = null;
        Console.WriteLine(numbers?.Length ?? -1);
        Console.WriteLine(numbers?[Say(0)] ?? -1);
        numbers ??= new int[] { 4, 5 };
        Console.WriteLine(numbers?[1] ?? -1);
        List<int>? list = null;
        list?.Add(1);
        list ??= new List<int>();
        list?.Add(2);
        Console.WriteLine(list?.Count ?? 0);
        Console.WriteLine(list?[0] ?? 0);
    }
}

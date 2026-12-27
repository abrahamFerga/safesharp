using System;

sealed class Node
{
    public int Value;
    public Node(int value) { Value = value; }
}

struct Item
{
    public Node? Node;
    public Node? Other;
    public string? Name;

    public Item(int value) { Node = new Node(value); Other = new Node(-value); Name = "item " + value; }

    public readonly int Sum() => (Node == null ? 0 : Node.Value) * 2 + (Other == null ? 0 : Other.Value);
}

static class Program
{
    static int Use(Item item) => item.Sum();

    static int UseNode(Node? node) => node == null ? 1000 : node.Value;

    // The variable is freed at the end on the paths that did not move it.
    static int OnOnePath(int i)
    {
        var item = new Item(i);
        if (i % 2 == 0) { return Use(item); }
        return i;
    }

    static int NotUsedAfter(int i)
    {
        var item = new Item(i);
        int result = 0;
        if (i > 1) { result = Use(item); }
        return result + i;
    }

    static int PartOnOnePath(Item item, int i)
    {
        int result = item.Sum();
        if (i % 2 == 0) { result += UseNode(item.Node); }
        if (i % 3 == 0) { result += UseNode(item.Other); }
        return result + (item.Name ?? "").Length;
    }

    static Item PutBack(Item item, bool move)
    {
        if (move)
        {
            Use(item);
            item = new Item(50);
        }

        return item;
    }

    static Item PartPutBack(Item item, int i)
    {
        if (i == 1) { UseNode(item.Node); item.Node = null; }
        else if (i == 2) { var node = item.Node; item.Node = item.Other; item.Other = node; }
        else { item.Other = null; }
        return item;
    }

    static Item Choose(bool first, Item a, Item b) => first ? a : b;

    static int InCondition(Item item, bool ask)
    {
        if (ask && Use(item) > 5) { return 1; }
        return ask ? 2 : 3;
    }

    static int BySwitch(Item item, int i)
    {
        switch (i)
        {
            case 0:
                return Use(item);
            case 1:
                var moved = item;
                moved.Node = null;
                return moved.Sum();
            case 2:
                item = default;
                break;
            default:
                item.Name += "?";
                break;
        }

        return item.Sum() + (item.Name ?? "").Length * 100;
    }

    static int Main()
    {
        for (int i = 0; i < 7; i++)
        {
            Console.WriteLine($"{OnOnePath(i)} {NotUsedAfter(i)} {PartOnOnePath(new Item(i), i)} {BySwitch(new Item(i), i)}");
        }

        for (int i = 0; i < 2; i++)
        {
            Console.WriteLine($"{PutBack(new Item(3), i == 1).Name} {Choose(i == 0, new Item(4), new Item(5)).Name}");
            Console.WriteLine($"{InCondition(new Item(3), i == 0)} {InCondition(new Item(9), i == 0)}");
        }

        for (int i = 1; i < 4; i++)
        {
            var item = PartPutBack(new Item(6), i);
            Console.WriteLine($"{item.Sum()} {item.Node == null} {item.Other == null}");
        }

        return 0;
    }
}

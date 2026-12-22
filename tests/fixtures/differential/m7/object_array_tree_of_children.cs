sealed class Tree
{
    public int Value;
    public Tree?[] Children;
    public Tree(int value, int width) { Value = value; Children = new Tree?[width]; }
}

static class Program
{
    static Tree Build(int depth, int value)
    {
        var t = new Tree(value, depth > 0 ? 2 : 0);
        if (depth > 0)
        {
            t.Children[0] = Build(depth - 1, value * 2);
            t.Children[1] = Build(depth - 1, value * 2 + 1);
        }

        return t;
    }

    static int Sum(in Tree t)
    {
        int s = t.Value;
        foreach (var child in t.Children)
        {
            if (child != null)
            {
                s += Sum(in child);
            }
        }

        return s;
    }

    static int Main()
    {
        var t = Build(3, 1);
        return Sum(in t);
    }
}

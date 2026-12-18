using System;

sealed class Tree { public int Key; public Tree? Left; public Tree? Right; }

static class Program
{
    static Tree RotateRight(Tree tree)
    {
        var pivot = tree.Left;
        if (pivot == null)
        {
            return tree;
        }

        tree.Left = pivot.Right;
        pivot.Right = tree;
        return pivot;
    }

    static void Mirror(ref Tree? tree)
    {
        if (tree == null)
        {
            return;
        }

        var left = tree.Left;
        tree.Left = tree.Right;
        tree.Right = left;
        Mirror(ref tree.Left);
        Mirror(ref tree.Right);
    }

    static void Show(in Tree? tree)
    {
        if (tree == null)
        {
            Console.Write('.');
            return;
        }

        Console.Write('(');
        Show(in tree.Left);
        Console.Write(tree.Key);
        Show(in tree.Right);
        Console.Write(')');
    }

    static Tree? Build(int from, int to)
    {
        if (from > to)
        {
            return null;
        }

        int middle = (from + to) / 2;
        return new Tree { Key = middle, Left = Build(from, middle - 1), Right = Build(middle + 1, to) };
    }

    static int Main()
    {
        var tree = Build(1, 6);
        Show(in tree);
        Console.WriteLine();
        if (tree != null)
        {
            tree = RotateRight(tree);
        }

        Show(in tree);
        Console.WriteLine();
        Mirror(ref tree);
        Show(in tree);
        Console.WriteLine();
        var moved = tree!.Left;
        int key = tree.Key;
        tree.Left = null;
        Show(in moved);
        Show(in tree);
        return key;
    }
}

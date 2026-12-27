using System;
using System.Collections.Generic;

struct Left { public Tree? Tree; public string? Name; }

struct Right { public Group? Group; public int Count; }

struct Both { public Left Left; public Right Right; }

sealed class Tree
{
    public int Value;
    public Both Parts;
    public Tree(int value) { Value = value; }
}

// The way back to a tree leads through a class and a list.
sealed class Group
{
    public Left First;
    public List<Tree>? More;
}

static class Program
{
    static Left Build(int depth, ref int next)
    {
        if (depth == 0) { return default; }
        var tree = new Tree(next++);
        tree.Parts.Left = Build(depth - 1, ref next);
        if (depth % 2 == 0)
        {
            var group = new Group { First = Build(depth - 1, ref next) };
            if (depth > 2) { group.More = new List<Tree> { new Tree(next++), new Tree(next++) }; }
            tree.Parts.Right = new Right { Group = group, Count = depth };
        }

        return new Left { Tree = tree, Name = "d" + depth };
    }

    static int Sum(in Left left)
    {
        if (left.Tree == null) { return 0; }
        return left.Tree.Value + Sum(in left.Tree.Parts.Left) + SumRight(in left.Tree.Parts.Right);
    }

    static int SumRight(in Right right)
    {
        if (right.Group == null) { return 0; }
        int sum = right.Count * 1000 + Sum(in right.Group.First);
        if (right.Group.More != null) { foreach (var tree in right.Group.More) { sum += tree.Value; } }
        return sum;
    }

    // Takes the tree apart and returns it with its halves exchanged.
    static Left Turn(Left left)
    {
        if (left.Tree == null) { return left; }
        var parts = left.Tree.Parts;
        left.Tree.Parts = default;
        if (parts.Right.Group != null)
        {
            var first = Turn(parts.Right.Group.First);
            parts.Right.Group.First = Turn(parts.Left);
            parts.Left = first;
        }
        else
        {
            parts.Left = Turn(parts.Left);
        }

        left.Tree.Parts = parts;
        left.Name += "t";
        return left;
    }

    static string Show(in Left left)
    {
        if (left.Tree == null) { return "."; }
        string text = left.Name + ":" + left.Tree.Value + "(" + Show(in left.Tree.Parts.Left);
        if (left.Tree.Parts.Right.Group != null) { text += " " + Show(in left.Tree.Parts.Right.Group.First); }
        return text + ")";
    }

    static int Main()
    {
        int next = 1;
        var root = Build(5, ref next);
        Console.WriteLine($"{Sum(in root)} {next}");
        Console.WriteLine(Show(in root));
        root = Turn(root);
        Console.WriteLine($"{Sum(in root)} {Show(in root)}");

        var right = root.Tree!.Parts.Left.Tree!.Parts.Right;
        root.Tree.Parts.Left.Tree.Parts.Right = default;
        Console.WriteLine($"{SumRight(in right)} {Sum(in root)}");
        root.Tree.Parts.Left = right.Group!.First;
        Console.WriteLine($"{right.Count} {Show(in root)}");
        return 0;
    }
}

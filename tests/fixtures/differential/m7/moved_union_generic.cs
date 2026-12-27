using System;

// A generic union of generic classes. The type argument is a value; the objects come from the classes.
sealed class Leaf<T> where T : unmanaged { public T Value; public Leaf(T value) { Value = value; } }

sealed class Branch<T> where T : unmanaged
{
    public Tree<T> Left;
    public Tree<T> Right;
    public Branch(Tree<T> left, Tree<T> right) { Left = left; Right = right; }
}

struct Label<T> where T : unmanaged { public Leaf<T>? Leaf; public T Extra; }

union Tree<T>(Leaf<T>, Branch<T>, Label<T>) where T : unmanaged
{
    public readonly bool IsLeaf => this is Leaf<T>;
}

static class Program
{
    static int Count<T>(in Tree<T> tree) where T : unmanaged => tree switch
    {
        Leaf<T> => 1,
        Branch<T> b => Count(in b.Left) + Count(in b.Right),
        Label<T> l => l.Leaf == null ? 0 : 1,
    };

    static T First<T>(Tree<T> tree) where T : unmanaged
    {
        while (tree is Branch<T> branch) { tree = branch.Left; }
        if (tree is Leaf<T> leaf) { return leaf.Value; }
        if (tree is Label<T> label) { return label.Extra; }
        return default;
    }

    static Tree<T> Mirror<T>(Tree<T> tree) where T : unmanaged
    {
        if (tree is not Branch<T> branch) { return tree; }
        Tree<T> left = Mirror(branch.Left);
        branch.Left = Mirror(branch.Right);
        branch.Right = left;
        return branch;
    }

    static int Sum(in Tree<int> tree) => tree switch
    {
        Leaf<int> l => l.Value,
        Branch<int> b => Sum(in b.Left) * 10 + Sum(in b.Right),
        Label<int> l => l.Extra + (l.Leaf == null ? 0 : l.Leaf.Value),
    };

    static void Main()
    {
        Tree<int> tree = new Branch<int>(new Leaf<int>(1), new Branch<int>(new Leaf<int>(2), new Label<int> { Leaf = new Leaf<int>(1), Extra = 2 }));
        Console.WriteLine($"{Count(in tree)} {Sum(in tree)} {tree.IsLeaf}");
        tree = Mirror(tree);
        Console.WriteLine($"{Count(in tree)} {Sum(in tree)}");
        Console.WriteLine(First(tree));
        Tree<bool> single = new Leaf<bool>(true);
        Console.WriteLine($"{single.IsLeaf} {First(single)}");
        Tree<char> pair = new Branch<char>(new Leaf<char>('a'), new Leaf<char>('b'));
        Console.WriteLine($"{Count(in pair)} {First(Mirror(pair))}");
    }
}

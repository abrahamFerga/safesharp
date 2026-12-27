using System;
using SafeSharp;

sealed class Tree
{
    private readonly int _value;
    private Option<Tree> _left = new None();
    private Option<Tree> _right = new None();
    public Tree(int value) { _value = value; }

    public bool Add(int value)
    {
        if (value == _value) { return false; }
        if (value < _value)
        {
            if (_left is Some<Tree> left) { return left.Value.Add(value); }
            _left = new Some<Tree>(new Tree(value));
            return true;
        }

        if (_right is Some<Tree> right) { return right.Value.Add(value); }
        _right = new Some<Tree>(new Tree(value));
        return true;
    }

    public int Depth()
    {
        int left = _left is Some<Tree> l ? l.Value.Depth() : 0;
        int right = _right is Some<Tree> r ? r.Value.Depth() : 0;
        return 1 + Math.Max(left, right);
    }

    public void Print()
    {
        if (_left is Some<Tree> left) { left.Value.Print(); }
        Console.Write($"{_value} ");
        if (_right is Some<Tree> right) { right.Value.Print(); }
    }

    // Gives a part of the tree away.
    public Option<Tree> CutLeft()
    {
        var left = _left;
        _left = new None();
        return left;
    }
}

static class Program
{
    static void Main()
    {
        var tree = new Tree(5);
        int added = 0;
        foreach (int value in new int[] { 3, 8, 1, 4, 9, 7, 3, 5 }) { added += tree.Add(value) ? 1 : 0; }
        tree.Print();
        Console.WriteLine($"{added} {tree.Depth()}");
        Tree left = tree.CutLeft().Unwrap();
        left.Print();
        Console.WriteLine(left.Depth());
        tree.Print();
        Console.WriteLine(tree.CutLeft().IsNone);
    }
}

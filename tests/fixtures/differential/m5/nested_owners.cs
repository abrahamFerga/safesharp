using System;

sealed class Leaf
{
    public int Value;
    public Leaf(int value) { Value = value; }
}

sealed class Branch
{
    public Leaf Left;
    public Leaf Right { get; set; }
    private int[] _items;
    public int Count { get; private set; }

    public Branch(Leaf left, Leaf right)
    {
        Left = left;
        Right = right;
        _items = new int[1];
    }

    public void Add(int item)
    {
        if (Count == _items.Length)
        {
            var larger = new int[_items.Length * 2];
            for (int i = 0; i < Count; i++) larger[i] = _items[i];
            _items = larger;
        }

        _items[Count++] = item;
    }

    public int Sum()
    {
        int sum = Left.Value + Right.Value;
        for (int i = 0; i < Count; i++) sum += _items[i];
        return sum;
    }

    public int Capacity => _items.Length;
}

sealed class Tree
{
    public Branch Near = new(new(1), new(2));
    public Branch Far { get; } = new(new(3), new(4));
    public Branch Spare = new(new(30), new(40));
}

static class Program
{
    static Leaf Make(int value) { Console.Write($"+{value} "); return new Leaf(value); }
    static void Replace(ref Leaf leaf, int value) { leaf = Make(value); }
    static void Bump(ref Leaf leaf) { leaf.Value++; }
    static int Read(in Branch branch) => branch.Sum();

    static int Main()
    {
        var tree = new Tree();
        for (int i = 0; i < 10; i++) { tree.Near.Add(i); tree.Far.Add(-i); }
        Console.WriteLine($"{tree.Near.Sum()} {tree.Far.Sum()} {tree.Near.Capacity}");
        tree.Near.Left = Make(50);
        tree.Near.Right = Make(60);
        Replace(ref tree.Spare.Left, 70);
        Bump(ref tree.Spare.Left);
        Console.WriteLine($"{Read(in tree.Near)} {tree.Far.Sum()} {Read(in tree.Spare)}");
        tree.Near = new(Make(5), Make(6));
        Console.WriteLine(tree.Near.Sum());
        {
            ref Branch spare = ref tree.Spare;
            spare.Add(1000);
            spare = new(Make(7), Make(8));
            spare.Add(9);
        }

        Console.WriteLine(tree.Spare.Sum());
        tree = new() { Near = new(Make(9), Make(10)) };
        Console.WriteLine($"{tree.Near.Sum()} {tree.Far.Sum()}");
        return tree.Far.Right.Value;
    }
}

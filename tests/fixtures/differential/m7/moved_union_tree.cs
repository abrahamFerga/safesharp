using System;

// A tree of a union of classes. The constructors assign the fields, so they need no initializer.
union Expr(Number, Sum, Negated);

sealed class Number { public int Value; public Number(int value) { Value = value; } }

sealed class Sum
{
    public Expr Left;
    public Expr Right;
    public Sum(Expr left, Expr right) { Left = left; Right = right; }
}

sealed class Negated
{
    public Expr Inner;
    public Negated(Expr inner) { Inner = inner; }
}

static class Program
{
    static int Evaluate(in Expr e) => e switch
    {
        Number n => n.Value,
        Sum s => Evaluate(in s.Left) + Evaluate(in s.Right),
        Negated n => -Evaluate(in n.Inner),
    };

    static string Text(in Expr e)
    {
        switch (e)
        {
            case Number n: return $"{n.Value}";
            case Sum s: return $"({Text(in s.Left)} + {Text(in s.Right)})";
            case Negated n: return $"-{Text(in n.Inner)}";
            default: return "?";
        }
    }

    static void Double(ref Expr e)
    {
        switch (e)
        {
            case Number n:
                n.Value *= 2;
                break;
            case Sum s:
                Double(ref s.Left);
                Double(ref s.Right);
                break;
            case Negated n:
                Double(ref n.Inner);
                break;
        }
    }

    // Takes the tree apart and builds another one of its nodes: --x is x, and the parts of a sum change places.
    static Expr Simplify(Expr e)
    {
        if (e is Negated outer)
        {
            Expr inner = Simplify(outer.Inner);
            if (inner is Negated second) { return second.Inner; }
            return new Negated(inner);
        }

        if (e is Sum sum)
        {
            Expr left = Simplify(sum.Left);
            Expr right = Simplify(sum.Right);
            return new Sum(right, left);
        }

        return e;
    }

    static Expr Build(int depth, ref int next)
    {
        if (depth == 0) { return new Number(next++); }
        if (depth % 2 == 0) { return new Negated(Build(depth - 1, ref next)); }
        Expr left = Build(depth - 1, ref next);
        return new Sum(left, Build(depth - 1, ref next));
    }

    static void Main()
    {
        Expr tree = new Sum(new Number(2), new Negated(new Negated(new Number(5))));
        Double(ref tree);
        Console.WriteLine($"{Text(in tree)} = {Evaluate(in tree)}");
        tree = Simplify(tree);
        Console.WriteLine($"{Text(in tree)} = {Evaluate(in tree)}");
        int next = 1;
        tree = Build(5, ref next);
        Console.WriteLine($"{Text(in tree)} = {Evaluate(in tree)}");
        if (tree is Sum root)
        {
            // Each part is a place like any other: replaced, exchanged and changed through the variable.
            root.Left = new Number(1);
            Double(ref root.Right);
            Expr old = root.Left;
            root.Left = root.Right;
            root.Right = old;
            Console.WriteLine(Text(in root.Left));
            tree = root;
        }

        Console.WriteLine($"{Text(in tree)} = {Evaluate(in tree)}");
    }
}

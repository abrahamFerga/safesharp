using System;
using System.Collections.Generic;
using System.Diagnostics.Contracts;

interface IExpr
{
    [Pure]
    int Eval();

    [Pure]
    string Text();
}

sealed class Num : IExpr
{
    public int V;

    public Num(int v) { V = v; }

    public int Eval() => V;

    public string Text() => "" + V;
}

sealed class Neg : IExpr
{
    public IExpr? Of;

    public Neg(IExpr of) { Of = of; }

    public int Eval() => -Of!.Eval();

    public string Text() => "-" + Of!.Text();
}

sealed class Add : IExpr
{
    public IExpr? L;
    public IExpr? R;

    public Add(IExpr l, IExpr r)
    {
        L = l;
        R = r;
    }

    public int Eval() => L!.Eval() + R!.Eval();

    public string Text() => "(" + L!.Text() + " + " + R!.Text() + ")";
}

sealed class Sum : IExpr
{
    public List<IExpr> Items = new List<IExpr>();
    public IExpr?[] Rest = new IExpr?[3];
    public IExpr?[]?[] Deep = new IExpr?[]?[2];

    public int Eval()
    {
        int sum = 0;
        foreach (IExpr item in Items)
        {
            sum += item.Eval();
        }

        foreach (IExpr? item in Rest)
        {
            if (item != null)
            {
                sum += item.Eval();
            }
        }

        return sum;
    }

    public string Text() => "sum of " + Items.Count;
}

struct Pair
{
    public IExpr? A;
    public IExpr? B;
}

sealed class Both : IExpr
{
    public Pair P;
    public string Name = "both" + 1;

    public int Eval() => (P.A == null ? 0 : P.A.Eval()) + (P.B == null ? 0 : P.B.Eval());

    public string Text() => Name;
}

static class Program
{
    static int Depth(in IExpr? e)
    {
        switch (e)
        {
            case Add add:
                int l = Depth(in add.L);
                int r = Depth(in add.R);
                return 1 + (l > r ? l : r);
            case Neg neg:
                return 1 + Depth(in neg.Of);
            default:
                return 1;
        }
    }

    // Takes the tree apart and builds another one.
    static IExpr Simplify(IExpr e)
    {
        if (e is Neg neg)
        {
            if (neg.Of == null)
            {
                return neg;
            }

            IExpr inner = Simplify(neg.Of);
            if (inner is Num number)
            {
                return new Num(-number.V);
            }

            return new Neg(inner);
        }

        if (e is Add add)
        {
            if (add.L == null || add.R == null)
            {
                return add;
            }

            IExpr l = Simplify(add.L);
            IExpr r = Simplify(add.R);
            if (l is Num && r is Num)
            {
                return new Num(l.Eval() + r.Eval());
            }

            return new Add(l, r);
        }

        return e;
    }

    static IExpr Chain(int length)
    {
        IExpr chain = new Num(1);
        for (int i = 0; i < length; i++)
        {
            if (i % 3 == 0)
            {
                chain = new Neg(chain);
            }
            else if (i % 3 == 1)
            {
                chain = new Add(new Num(i), chain);
            }
            else
            {
                var both = new Both();
                both.P.A = new Num(1);
                both.P.B = chain;
                var sum = new Sum();
                sum.Items.Add(both);
                sum.Rest[1] = new Num(2);
                IExpr?[] deep = new IExpr?[1];
                deep[0] = sum;
                var outer = new Sum();
                outer.Deep[1] = deep;
                chain = outer;
            }
        }

        return chain;
    }

    static IExpr Four()
    {
        var sum = new Sum();
        sum.Items.Add(new Num(1));
        sum.Items.Add(new Neg(new Num(-1)));
        sum.Rest[2] = new Num(2);
        return sum;
    }

    static void Main()
    {
        IExpr e = new Add(new Num(1), new Neg(new Add(new Num(2), new Num(3))));
        Console.WriteLine(e.Text() + " = " + e.Eval() + ", depth " + Depth(in e));
        e = new Add(e, Four());
        Console.WriteLine(e.Text() + " = " + e.Eval());
        e = Simplify(e);
        Console.WriteLine(e.Text() + " = " + e.Eval() + ", depth " + Depth(in e));

        // Freed without a nested call for each object.
        IExpr chain = Chain(100_000);
        Console.WriteLine(chain.Text());
        chain = new Num(0);
        Console.WriteLine(chain.Eval());
    }
}

using System;
using System.Collections.Generic;
using System.Diagnostics.Contracts;

interface IShape
{
    [Pure]
    int Area();
}

sealed class Square : IShape
{
    public int A = 2;

    public int Area() => A * A;
}

sealed class Rect : IShape
{
    public int W = 3;
    public string? Name;

    public int Area() => W;
}

sealed class Dot : IShape
{
    public int Area() => 0;
}

// Implements the interface, but no object of it gets behind it.
sealed class Never : IShape
{
    public int Area() => -1;
}

// No class implements it.
interface INothing
{
    [Pure]
    int Value();
}

sealed class Holder
{
    public IShape Main = new Square();
    public IShape? Other;
}

static class Program
{
    static int Not(in IShape? s)
    {
        if (s is not Square q)
        {
            return -1;
        }

        return q.A;
    }

    static int Kind(in IShape? s) => s switch { Square or Rect => 1, null => 2, Never => 3, _ => 4 };

    static int KindOfObject(in IShape s) => s switch { not Square => 1, _ => 2 };

    static bool IsSomething(in IShape? s) => s is not null;

    static bool IsEither(in IShape? s) => s is Square or null;

    static int Take(Square s) => s.A;

    static int TakeOrRead(IShape s)
    {
        switch (s)
        {
            case Square q:
                return 100 + Take(q);
            case Rect r:
                r.W++;
                return r.W;
            case Never:
                return -7;
            default:
                return s.Area();
        }
    }

    // The same object, seen through both.
    static int Change(ref IShape s)
    {
        if (s is Square q)
        {
            q.A += 5;
        }

        return s.Area();
    }

    static void TakeOut(ref Holder h)
    {
        if (h.Other is Square q)
        {
            q.A = 7;
            Console.WriteLine(Take(q));
            h.Other = null;
        }

        Console.WriteLine(h.Other == null);
    }

    static int Nothing(in INothing? n) => n == null ? 0 : n.Value();

    static int Early(IShape s, bool isEarly)
    {
        if (isEarly)
        {
            return 1;
        }

        if (s is Rect r)
        {
            IShape again = r;
            return again.Area();
        }

        return 2;
    }

    static void Main()
    {
        var square = new Square();
        var rect = new Rect();
        IShape? none = null;
        IShape? dot = new Dot();
        Console.WriteLine($"{Not(square)} {Not(rect)} {Not(in none)}");
        Console.WriteLine($"{Kind(square)} {Kind(rect)} {Kind(in none)} {Kind(in dot)}");
        Console.WriteLine($"{KindOfObject(square)} {KindOfObject(rect)}");
        Console.WriteLine($"{IsSomething(square)} {IsSomething(in none)} {IsEither(square)} {IsEither(rect)} {IsEither(in none)}");
        Console.WriteLine($"{TakeOrRead(new Square())} {TakeOrRead(new Rect())} {TakeOrRead(new Dot())}");

        IShape changed = square;
        Console.WriteLine(Change(ref changed));
        changed = rect;
        Console.WriteLine(Change(ref changed));
        if (changed is Rect named)
        {
            named.Name = "a" + named.W;
            Console.WriteLine(named.Name);
        }

        var holder = new Holder { Other = new Square() };
        TakeOut(ref holder);
        holder.Other = new Rect();
        TakeOut(ref holder);
        holder.Other = null;
        TakeOut(ref holder);
        Console.WriteLine(holder.Main is Square inside ? inside.A : 0);

        INothing? nothing = null;
        Console.WriteLine(Nothing(in nothing));
        Console.WriteLine($"{Early(new Rect(), true)} {Early(new Rect(), false)} {Early(new Square(), false)}");

        // A variable gets objects of different classes in a loop.
        IShape? s = new Square();
        for (int i = 0; i < 6; i++)
        {
            if (s is Square)
            {
                s = new Rect { W = i };
                if (i == 0)
                {
                    continue;
                }
            }
            else if (s is Rect r)
            {
                Console.WriteLine($"{i} {r.W} {r.Name == null}");
                s = null;
            }
            else
            {
                s = new Square { A = i };
            }
        }

        Console.WriteLine(s == null ? "null" : "" + s.Area());
    }
}

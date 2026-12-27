using System;

// MovedUnionTests runs this program with much longer lists, too. Classes that contain themselves only through unions, also through a
// struct in the union. Neither building nor freeing the list may need a deep stack.
struct End { public int Code; }

sealed class Cell
{
    public int Value;
    public List Next;
    public Cell(int value, List next) { Value = value; Next = next; }
}

struct Named { public Far? Far; public string? Name; }

sealed class Far
{
    public int Value;
    public List Back;
    public Far(int value, List back) { Value = value; Back = back; }
}

union List(End, Cell, Named)
{
    public readonly int First() => this switch { Cell c => c.Value, Named n => n.Far == null ? -1 : n.Far.Value, End e => e.Code };
}

sealed class Holder { public List Left; public List Right; public Holder(List left, List right) { Left = left; Right = right; } }

static class Program
{
    static List Build(int count)
    {
        List list = new End();
        for (int i = 0; i < count; i++) { list = new Cell(i, list); }
        return list;
    }

    // Two kinds of links, one after the other.
    static List BuildMixed(int count)
    {
        List list = new End { Code = 3 };
        for (int i = 0; i < count; i++)
        {
            if (i % 2 == 0) { list = new Cell(i, list); }
            else { list = new Named { Far = new Far(i, list), Name = "far" }; }
        }

        return list;
    }

    // Each step frees one cell.
    static long Consume(List list)
    {
        long sum = 0;
        while (list is Cell cell)
        {
            sum += cell.Value;
            list = cell.Next;
        }

        return sum;
    }

    static long ConsumeMixed(List list)
    {
        long sum = 0;
        while (true)
        {
            if (list is Cell cell) { sum += cell.Value; list = cell.Next; }
            else if (list is Named named)
            {
                if (named.Far == null) { return sum; }
                sum += named.Far.Value * 2L;
                list = named.Far.Back;
            }
            else { return sum * 10 + list.First(); }
        }
    }

    static List Reverse(List list)
    {
        List done = new End();
        while (list is Cell cell)
        {
            list = cell.Next;
            cell.Next = done;
            done = cell;
        }

        return done;
    }

    static void Main()
    {
        const int Count = 500;
        var list = Build(Count);
        Console.WriteLine(list.First());
        list = Reverse(list);
        Console.WriteLine(list.First());
        Console.WriteLine(Consume(list));
        Console.WriteLine(ConsumeMixed(BuildMixed(Count)));

        // Freed as a whole: as a variable, by an assignment, by a pattern that takes it, in a field, and as a result that nobody takes.
        list = Build(Count);
        list = new End { Code = 7 };
        Console.WriteLine(list.First());
        BuildMixed(Count);
        list = Build(Count);
        if (list is Cell first) { first.Next = new End(); list = first; }
        Console.WriteLine($"{list.First()} {Consume(list)}");
        if (Build(Count) is Cell looked) { Console.WriteLine(looked.Value); }
        var holder = new Holder(Build(Count), BuildMixed(Count));
        holder.Left = new End { Code = 9 };
        Console.WriteLine($"{holder.Left.First()} {holder.Right.First()}");
        var last = BuildMixed(Count);
        Console.WriteLine(last.First());
    }
}

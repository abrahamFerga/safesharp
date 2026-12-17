using System;

sealed class Box
{
    public int Value;
    public Box(int value) { Value = value; }
    public static Box operator +(Box a, Box b) => new(a.Value + b.Value);
}

static class Program
{
    static Box Choose(bool first, Box a, Box b) => first ? a : b;

    static Box Find(int n)
    {
        switch (n)
        {
            case 0: return new Box(10);
            case 1: var box = new Box(20); box.Value++; return box;
            default: return Choose(n > 5, new Box(30), new Box(40));
        }
    }

    static int Use(Box box) { box.Value *= 2; return box.Value; }

    static int Main()
    {
        for (int i = 0; i < 8; i += 3) Console.WriteLine(Find(i).Value);
        Console.WriteLine(Find(1).Value);
        var sum = new Box(1) + new Box(2) + new Box(3);
        Console.WriteLine(sum.Value);
        Box current = sum;
        for (int i = 0; i < 4; i++)
        {
            var next = new Box(i);
            if (i % 2 == 0) { current = next; continue; }
            Console.WriteLine(Use(next) + current.Value);
        }

        Box late;
        if (current.Value > 1) late = current; else late = new Box(-1);
        Console.WriteLine(late.Value);
        var moved = late.Value > 100 ? late : new Box(77);
        late = new Box(5);
        Console.WriteLine(moved.Value + late.Value);
        new Box(99);
        _ = new Box(98);
        return (late.Value > 0 ? new Box(3) : new Box(4)).Value;
    }
}

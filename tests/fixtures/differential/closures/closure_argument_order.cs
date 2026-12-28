using System;

sealed class Box
{
    public int Value;

    public Box(int value)
    {
        Value = value;
    }

    public int Get() => Value;
}

static class Program
{
    static int Combine(Func<int> f, int value) => f() * 100 + value;

    static int Both(Func<int> f) => Combine(f, f());

    static int Replace(ref Box box)
    {
        box = new Box(box.Value + 7);
        return 3;
    }

    static void Main()
    {
        // A lambda captures the variable and not its value, so it sees what the next argument does.
        int n = 1;
        Console.WriteLine(Combine(() => n++, n = 5));
        Console.WriteLine(Combine(() => n, n++));
        Console.WriteLine(Both(() => ++n));
        var box = new Box(1);
        Console.WriteLine(Combine(() => box.Value, Replace(ref box)));
        Console.WriteLine(Combine(box.Get, 1));
    }
}

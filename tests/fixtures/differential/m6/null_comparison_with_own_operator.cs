using System;

sealed class Box
{
    public int Value;

    public static bool operator ==(Box? left, Box? right)
    {
        Console.Write("called ");
        return false;
    }

    public static bool operator !=(Box? left, Box? right) => !(left == right);
}

static class Program
{
    static int Main()
    {
        Box? box = null;
        Console.WriteLine(box is null);
        Console.WriteLine(box is not null);
        Console.WriteLine(box == null);
        box = null;
        Console.WriteLine(box != null);
        return 0;
    }
}

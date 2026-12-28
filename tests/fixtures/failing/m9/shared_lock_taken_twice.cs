using System;
using SafeSharp;

static class Program
{
    static int Main()
    {
        var number = new Shared<Locked<int>>(new Locked<int>(1));
        var twice = new Twice { Number = number };
        Console.Write("before ");
        number.Value.Change(ref twice);
        return 0;
    }
}

struct Twice : IChange<int>
{
    public Shared<Locked<int>>? Number;

    public void Change(ref int value)
    {
        value++;
        if (Number != null)
        {
            var add = new Add();
            Number.Value.Change(ref add);
        }
    }
}

struct Add : IChange<int>
{
    public void Change(ref int value)
    {
        value++;
    }
}

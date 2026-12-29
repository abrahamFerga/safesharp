using System;

sealed class Item : IComparable<Item>
{
    private int _count;

    public int CompareTo(Item? other)
    {
        _count++;
        return _count;
    }
}

static class Program
{
    static int Main() => 0;
}

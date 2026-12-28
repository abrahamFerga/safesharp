using System;

sealed class Item : IComparable<Item>
{
    public int Value;

    public int CompareTo(Item? other)
    {
        if (other != null)
        {
            other.Value = 0;
        }

        return 0;
    }
}

static class Program
{
    static int Main() => 0;
}

using System;

sealed class Item : IEquatable<Item>
{
    public int Value;

    public bool Equals(Item? other) => other != null && other.Value == Value;

    public override bool Equals(object? other) => false;

    public override int GetHashCode() => Value;
}

static class Program
{
    static int Main()
    {
        var item = new Item();
        object other = item;
        return item.Equals(other) ? 1 : 0;
    }
}

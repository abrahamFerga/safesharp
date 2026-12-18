using System;

sealed class Item { public int Value; public Item(int value) { Value = value; } }

sealed class Holder
{
    private Item? _item;
    private int _changes;

    public Holder(Item? item) { _item = item; }

    public void Set(Item? item)
    {
        _item = item;
        _changes++;
    }

    public bool IsEmpty => _item == null;

    public int Value => _item == null ? 0 : _item.Value;

    public int Changes => _changes;

    public Item? Swap(Item? item)
    {
        var old = _item;
        _item = item;
        return old;
    }
}

static class Program
{
    static int Value(in Item? item) => item is null ? -1 : item.Value;

    static int Main()
    {
        var holder = new Holder(null);
        Console.WriteLine(holder.IsEmpty);
        holder.Set(new Item(4));
        Console.WriteLine(holder.Value);
        holder.Set(null);
        Console.WriteLine(holder.Value);
        Item? item = new Item(6);
        holder.Set(item);
        var old = holder.Swap(new Item(7));
        Console.WriteLine(Value(in old) * 10 + holder.Value);
        old = holder.Swap(null);
        Console.WriteLine(Value(in old));
        old = holder.Swap(old);
        Console.WriteLine(Value(in old));
        holder = new Holder(new Item(9));
        holder.Set(new Item(8));
        return holder.Value * 10 + holder.Changes;
    }
}

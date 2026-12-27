using System;

sealed class Node { public int Value; }

struct Slot
{
    public Node? Item;
    public int Count;
    public Slot(Node? item, int count) { Item = item; Count = count; }
}

// A method that returns a shared reference changes nothing, so it can be called behind 'in'.
sealed class Keeper
{
    private Slot _slot;
    private Node? _node = new Node();
    public Keeper(int count) { _slot = new Slot(new Node(), count); }
    public ref readonly Slot Current => ref _slot;
    public ref readonly Node? Node => ref _node;
    public ref Slot Open => ref _slot;
    public void Set(int count) { _slot = new Slot(null, count); }
}

static class Program
{
    static int Read(in Keeper keeper) =>
        keeper.Current.Count + (keeper.Node == null ? 0 : 10) + (keeper.Current.Item == null ? 0 : 100);

    static int Main()
    {
        var keeper = new Keeper(3);
        Console.WriteLine(Read(in keeper));
        keeper.Open.Count = 5;
        Console.WriteLine(Read(in keeper));
        keeper.Set(7);
        Console.WriteLine(Read(in keeper));
        return 0;
    }
}

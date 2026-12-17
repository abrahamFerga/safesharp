using System;

sealed class Bag
{
    public int Count;
    public int Last;
    public void Add(int item) { Last = item; Count++; }
    public int Double() { Count *= 2; return Count; }
}

static class Program
{
    static int Main()
    {
        var bag = new Bag();
        bag.Add(bag.Count + 5);
        bag.Add(bag.Last);
        bag.Add(bag.Double() + bag.Count);
        return bag.Last * 10 + bag.Count;
    }
}

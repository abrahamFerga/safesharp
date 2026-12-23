using System;

sealed class Holder<T>
{
    private T? _value;
    private int _puts;
    public Holder(T value) { _value = value; }
    public void Clear() { _value = default; }
    public void Put(T value) { _value = value; _puts++; }
    public T? Look() => _value;
    public int Puts => _puts;
}

static class Program
{
    static int ClearAndCount(ref Holder<int> holder)
    {
        holder.Clear();
        return holder.Look() + holder.Puts + 5;
    }

    static int Main()
    {
        var holder = new Holder<int>(3);
        int before = holder.Look();
        holder.Put(ClearAndCount(ref holder));
        int after = holder.Look();
        holder.Put(holder.Look() + 1);
        holder.Clear();
        Console.WriteLine($"{before} {after} {holder.Look()} {holder.Puts}");
        return before * 10 + after;
    }
}

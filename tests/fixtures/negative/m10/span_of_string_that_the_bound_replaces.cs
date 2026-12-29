using System;

sealed class Names
{
    private string _name = "first";
    private int _count;

    private int Count()
    {
        _name = "other" + _count;
        return ++_count;
    }

    public ReadOnlySpan<char> Next() => _name.AsSpan(Count());
}

static class Program
{
    static int Main()
    {
        return new Names().Next().Length;
    }
}

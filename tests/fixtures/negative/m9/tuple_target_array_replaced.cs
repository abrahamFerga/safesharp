using System;
using System.Collections.Generic;

sealed class Holder
{
    public int[] Items = new int[2];

    public int Replace()
    {
        Items = new int[1];
        return 7;
    }
}

static class Program
{
    static void Main()
    {
        var holder = new Holder();
        (holder.Items[1], holder.Items[0]) = (holder.Replace(), 2);
    }
}

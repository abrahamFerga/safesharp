using System;

sealed class Box
{
    public int[] Items { get; set; } = new int[] { 1 };
    public Span<int> Show() => Items;
    public void Replace() => Items = new int[] { 2 };
}

static class Program
{
    static int Main()
    {
        var box = new Box();
        Span<int> span = box.Show();
        box.Replace();
        return span[0];
    }
}

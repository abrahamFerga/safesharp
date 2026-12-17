sealed class List { public int[] Items = new int[2]; }

static class Program
{
    static int[] Steal(ref List list) { var items = list.Items; return items; }

    static int Main()
    {
        var list = new List();
        return Steal(ref list).Length;
    }
}

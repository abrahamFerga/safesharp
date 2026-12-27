using System.Collections.Generic;

sealed class Node { public int Value; }

union Content(Node, int);


static class Program
{
    static int Main()
    {
        var contents = new Dictionary<int, Content>();
        return contents.Count;
    }
}

sealed class Counter { public int Count; public void Next() { Count++; } }

static class Program
{
    static int Main()
    {
        var counter = new Counter();
        ref readonly int r = ref counter.Count;
        counter.Next();
        return r;
    }
}

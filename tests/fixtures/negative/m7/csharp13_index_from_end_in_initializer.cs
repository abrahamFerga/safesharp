sealed class Holder
{
    public int[] Values = new int[3];
}

static class Program
{
    static int Main()
    {
        Holder holder = new Holder { Values = { [^1] = 5 } };
        return holder.Values[2];
    }
}

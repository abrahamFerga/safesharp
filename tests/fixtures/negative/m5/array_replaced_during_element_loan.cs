static class Program
{
    static int Main()
    {
        var a = new int[3];
        ref int r = ref a[1];
        a = new int[5];
        r = 1;
        return a.Length;
    }
}

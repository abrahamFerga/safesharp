static class Program
{
    static int Main()
    {
        int a = 1, b = 2;
        ref int r = ref a;
        r = ref b;
        return r;
    }
}

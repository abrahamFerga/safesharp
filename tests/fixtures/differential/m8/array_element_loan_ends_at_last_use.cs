static class Program
{
    static int Main()
    {
        var a = new int[2];
        ref int first = ref a[0];
        first = 1;
        ref int second = ref a[1];
        second = 2;
        return second + a[0];
    }
}

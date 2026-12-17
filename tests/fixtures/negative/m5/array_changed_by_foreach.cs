static class Program
{
    static int Main()
    {
        var a = new int[3];
        int sum = 0;
        foreach (int x in a)
        {
            a[0] = x;
            sum += x;
        }

        return sum;
    }
}

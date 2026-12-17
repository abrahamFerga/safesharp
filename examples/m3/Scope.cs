static class Program
{
    static int Main()
    {
        int x = 40;
        {
            ref int loan = ref x;
            loan = loan + 2;
        }
        return x;
    }
}

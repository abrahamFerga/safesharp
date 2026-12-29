static class Program
{
    static int Main()
    {
        int number = 3;
        return number switch
        {
            < 3 => 1,
            >= 3 when number > 1 => 2,
        };
    }
}

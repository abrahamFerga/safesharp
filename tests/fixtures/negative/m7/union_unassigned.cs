using SafeSharp;

static class Program
{
    static int Main()
    {
        for (int i = 0; i < 3; i++)
        {
            Option<int> o;
            if (i == 1)
            {
                o = new Some<int>(i);
            }

#pragma warning disable CS8887
            if (o is Some<int>)
            {
                return 1;
            }
        }

        return 0;
    }
}

static class Program
{
    static int Main()
    {
        int found = 0;
        outer: for (int i = 0; i < 3; i++)
        {
            for (int j = 0; j < 3; j++)
            {
                if (i * j == 2)
                {
                    found = i;
                    break outer;
                }
            }
        }

        return found;
    }
}

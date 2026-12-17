// Counts the primes below one million with a sieve and returns 42 if there are 78498.
static class Program
{
    static int[] Sieve(int limit)
    {
        var composite = new int[limit];
        int i = 2;
        while (i * i < limit)
        {
            if (composite[i] == 0)
            {
                int multiple = i * i;
                while (multiple < limit)
                {
                    composite[multiple] = 1;
                    multiple = multiple + i;
                }
            }
            i = i + 1;
        }
        return composite;
    }

    static int CountZeros(int[] values, int first)
    {
        int count = 0;
        int i = first;
        while (i < values.Length)
        {
            if (values[i] == 0) { count = count + 1; }
            i = i + 1;
        }
        return count;
    }

    static int Main()
    {
        if (CountZeros(Sieve(1000000), 2) == 78498) { return 42; }
        return 1;
    }
}

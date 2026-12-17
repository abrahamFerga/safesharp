static class Program
{
    static bool[] Sieve(int limit)
    {
        var composite = new bool[limit];
        for (int i = 2; i * i < limit; i++)
        {
            if (composite[i]) { continue; }
            for (int multiple = i * i; multiple < composite.Length; multiple += i) { composite[multiple] = true; }
        }
        return composite;
    }

    static int Main()
    {
        int count = 0;
        foreach (bool isComposite in System.MemoryExtensions.AsSpan(Sieve(1_000_000), 2)) { count += isComposite ? 0 : 1; }
        return count == 78_498 ? 42 : 1;
    }
}

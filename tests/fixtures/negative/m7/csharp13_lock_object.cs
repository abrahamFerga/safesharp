static class Program
{
    static int Main()
    {
        int count = 0;
        System.Threading.Lock gate = new System.Threading.Lock();
        lock (gate)
        {
            count = 1;
        }

        return count;
    }
}

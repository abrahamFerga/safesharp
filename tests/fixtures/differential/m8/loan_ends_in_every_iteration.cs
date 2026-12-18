static class Program
{
    static int Main()
    {
        int[] values = new int[4];
        int sum = 0;
        int i = 0;
        while (i < values.Length)
        {
            ref int slot = ref values[i];
            slot = i * 3;
            sum = sum + values[i];
            i = i + 1;
        }

        return sum;
    }
}

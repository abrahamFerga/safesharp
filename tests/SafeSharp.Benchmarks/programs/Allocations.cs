// 200,000 arrays of 1 to 64 elements and as many objects, each used briefly and then dropped.
sealed class Total { public int Sum; public int Count; }

static class Program
{
    static int[] Make(int length, int seed)
    {
        var values = new int[length];
        int i = 0;
        while (i < values.Length)
        {
            values[i] = seed + i;
            i = i + 1;
        }
        return values;
    }

    static Total Add(int[] values)
    {
        var total = new Total();
        int i = 0;
        while (i < values.Length)
        {
            total.Sum = total.Sum + values[i];
            i = i + 1;
        }
        total.Count = values.Length;
        return total;
    }

    static int Main()
    {
        int sum = 0;
        int length = 1;
        int i = 0;
        while (i < 200000)
        {
            Total total = Add(Make(length, i));
            sum = sum * 31 + total.Sum + total.Count;
            length = length + 5;
            if (length > 64) { length = length - 64; }
            i = i + 1;
        }
        if (sum == -927254624) { return 42; }
        return 1;
    }
}

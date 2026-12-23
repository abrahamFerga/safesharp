sealed class Total
{
    public int Sum;

    public void operator +=(int value)
    {
        Sum = Sum + value;
    }
}

static class Program
{
    static int Main()
    {
        Total total = new Total();
        return total.Sum;
    }
}

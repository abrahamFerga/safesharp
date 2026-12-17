sealed class Box { public int Value; }

static class Program
{
    static int Take(Box box) => box.Value;

    static int Main()
    {
        var a = new Box();
        int sum = 0;
        for (int i = 0; i < 2; i++)
        {
            sum += Take(a);
        }

        return sum;
    }
}

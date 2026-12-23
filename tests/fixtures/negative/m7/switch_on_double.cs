static class Program
{
    static int Kind(double number)
    {
        switch (number)
        {
            case 1.5:
                return 1;
            default:
                return 0;
        }
    }

    static int Main() => Kind(1.5);
}

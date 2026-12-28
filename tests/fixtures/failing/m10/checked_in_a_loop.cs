using System;

static class Program
{
    static int Main()
    {
        int product = 1;
        for (int i = 1; ; i++)
        {
            product = checked(product * i);
            Console.WriteLine(product);
        }
    }
}

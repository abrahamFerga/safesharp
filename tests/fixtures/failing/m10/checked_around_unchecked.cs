using System;

static class Program
{
    static int Main()
    {
        int o = 5;
        byte b = 100;
        checked
        {
            b += unchecked((byte)(300 + o));
            Console.WriteLine(b);
            b += unchecked((byte)(400 + o));
            Console.WriteLine(b);
            return b;
        }
    }
}

using System;

static class Program
{
    static void Main()
    {
        int n = 1;
        string s = "a" + n;
        Console.WriteLine(s.ToUpper(System.Globalization.CultureInfo.InvariantCulture));
    }
}

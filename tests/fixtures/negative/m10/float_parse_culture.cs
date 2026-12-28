using System;

static class Program
{
    static void Main()
    {
        string text = "1.5";
        Console.WriteLine(double.Parse(text, System.Globalization.CultureInfo.InvariantCulture));
    }
}

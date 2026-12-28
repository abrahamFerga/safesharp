using System;

static class Program
{
    static void Main()
    {
        var builder = new System.Text.StringBuilder();
        builder.Append($"{1.5:F1}{2.5:N1}");
        Console.WriteLine(builder.ToString());
    }
}

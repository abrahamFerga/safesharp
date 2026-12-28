using System;

static class Program
{
    static void Main()
    {
        double sum = 0;
        string[] texts = { "1e1", "2E+1", "3e" };
        for (int i = 0; i < texts.Length; i++)
        {
            sum += double.Parse(texts[i]);
            Console.WriteLine($"{sum:F1}");
        }
    }
}

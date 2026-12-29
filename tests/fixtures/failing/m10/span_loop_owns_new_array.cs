using System;

static class Program
{
    static void Main()
    {
        int[] data = { 1, 2, 3 };
        foreach (int x in data.AsSpan())
        {
            Span<string> texts = new string[] { x.ToString() + "!" };
            Console.WriteLine(texts[x - 1]);
        }
    }
}

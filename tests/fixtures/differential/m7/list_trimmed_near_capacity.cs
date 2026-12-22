using System;
using System.Collections.Generic;

static class Program
{
    static void Main()
    {
        // TrimExcess keeps the array while the list fills at least 90% of it.
        foreach (int capacity in new[] { 0, 1, 9, 10, 11, 20, 21 })
        {
            Console.Write(capacity);
            Console.Write(':');
            for (int count = 0; count <= capacity; count++)
            {
                var list = new List<int>(capacity);
                for (int i = 0; i < count; i++)
                {
                    list.Add(i);
                }

                list.TrimExcess();
                Console.Write(' ');
                Console.Write(list.Capacity);
            }

            Console.WriteLine();
        }
    }
}

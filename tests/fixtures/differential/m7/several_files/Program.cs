using System;
using Shapes;
using Text;

internal static class Program
{
    private static int Main()
    {
        var store = new Store<Shape>(2);
        store.Add(new Shape("square", 4));
        store.Add(new Shape(Names.Join("tri", "angle"), 3));
        store.Add(new Shape("line", 1));

        // The method that lends is in another file, and so is the generic code.
        store.Last().Sides += 1;
        int sum = 0;
        for (int i = 0; i < store.Count; i++)
        {
            Console.WriteLine($"{store[i].Name} {store[i].Sides}");
            sum += store[i].Sides;
        }

        return sum + Limits.Most;
    }
}

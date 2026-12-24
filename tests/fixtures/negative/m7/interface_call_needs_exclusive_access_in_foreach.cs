using System.Collections.Generic;

interface IShape
{
    int Area();
}

static class Program
{
    static int Sum<T>(in List<T> shapes)
        where T : IShape
    {
        int sum = 0;
        foreach (var shape in shapes)
        {
            sum += shape.Area();
        }

        return sum;
    }

    static int Main() => 0;
}

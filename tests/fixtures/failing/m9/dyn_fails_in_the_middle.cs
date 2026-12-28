using System;
using System.Collections.Generic;

interface IStep
{
    int Run(int value);
}

sealed class Divide : IStep
{
    public int By;

    public int Run(int value) => value / By--;
}

sealed class Twice : IStep
{
    public IStep First = new Divide { By = 3 };
    public string Name = "twice" + 1;

    public int Run(int value)
    {
        int once = First.Run(value);
        return First.Run(once);
    }
}

static class Program
{
    static void Main()
    {
        var steps = new List<IStep>();
        steps.Add(new Twice());
        steps.Add(new Divide { By = 1 });
        for (int i = 0; i < 3; i++)
        {
            foreach (IStep step in steps)
            {
                Console.Write(step.Run(100) + " ");
            }
        }
    }
}

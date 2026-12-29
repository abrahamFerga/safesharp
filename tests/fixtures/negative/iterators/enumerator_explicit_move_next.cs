using System;
using System.Collections;
using System.Collections.Generic;

internal sealed class Steps : IEnumerator<int>
{
    private int _step;
    public int Current => _step;
    object IEnumerator.Current => _step;
    public bool MoveNext() => ++_step < 4;
    bool IEnumerator.MoveNext() => (_step += 10) < 40;
    void IEnumerator.Reset()
    {
    }

    public void Dispose()
    {
    }
}

internal sealed class Stairs : IEnumerable<int>
{
    public Steps GetEnumerator() => new Steps();
    IEnumerator<int> IEnumerable<int>.GetEnumerator() => GetEnumerator();
    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
}

internal static class Program
{
    private static int Sum(IEnumerable<int> numbers)
    {
        int sum = 0;
        foreach (int number in numbers)
        {
            sum += number;
        }

        return sum;
    }

    private static void Main() => Console.WriteLine(Sum(new Stairs()));
}

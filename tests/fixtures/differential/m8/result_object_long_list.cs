using System;
using SafeSharp;

// The class contains itself only through the result.
sealed class Cell
{
    public int Number;
    public Result<Cell, int> Next;
    public Cell(int number, Result<Cell, int> next) { Number = number; Next = next; }
}

static class Program
{
    const int Count = 500;

    static void Main()
    {
        Result<Cell, int> list = new Err<int>(-1);
        for (int i = 0; i < Count; i++) { list = new Ok<Cell>(new Cell(i, list)); }
        Console.WriteLine(list is Ok<Cell> first ? first.Value.Number : -1);

        long sum = 0;
        for (int i = 0; i < Count / 2; i++)
        {
            Cell cell = list.Unwrap();
            sum += cell.Number;
            list = cell.Next;
        }

        Console.WriteLine(sum);
        Console.WriteLine(list.IsOk);
    }
}

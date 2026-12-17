using System;

static class Program
{
    static int Fibonacci(int n) => n < 2 ? n : Fibonacci(n - 1) + Fibonacci(n - 2);
    static int Ackermann(int m, int n) => m == 0 ? n + 1 : n == 0 ? Ackermann(m - 1, 1) : Ackermann(m - 1, Ackermann(m, n - 1));
    static bool IsEven(int n) => n == 0 || IsOdd(n - 1);
    static bool IsOdd(int n) => n != 0 && IsEven(n - 1);

    static void Sort(ref int[] items, int low, int high)
    {
        if (low >= high) return;
        int pivot = items[(low + high) / 2], i = low, j = high;
        while (i <= j)
        {
            while (items[i] < pivot) i++;
            while (items[j] > pivot) j--;
            if (i <= j)
            {
                int t = items[i];
                items[i++] = items[j];
                items[j--] = t;
            }
        }

        Sort(ref items, low, j);
        Sort(ref items, i, high);
    }

    static int Solve(ref int[] columns, int row)
    {
        if (row == columns.Length) return 1;
        int count = 0;
        for (int c = 0; c < columns.Length; c++)
        {
            bool free = true;
            for (int r = 0; r < row && free; r++)
            {
                int d = columns[r] - c;
                free = d != 0 && d != row - r && d != r - row;
            }

            if (free) { columns[row] = c; count += Solve(ref columns, row + 1); }
        }

        return count;
    }

    static int Main()
    {
        Console.WriteLine($"{Fibonacci(20)} {Ackermann(2, 3)} {IsEven(1000)} {IsOdd(1000)}");
        var items = new int[50];
        int seed = 12345;
        for (int i = 0; i < items.Length; i++) { seed = seed * 1103515245 + 12345; items[i] = (seed >>> 16) % 1000; }
        int last = items.Length - 1;
        Sort(ref items, 0, last);
        foreach (int item in items) Console.Write($"{item} ");
        Console.WriteLine();
        var board = new int[6];
        return Solve(ref board, 0);
    }
}
